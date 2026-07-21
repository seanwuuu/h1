using Hardware.ControlCard.Base;
using Hardware.Probe.Events;
using Hardware.Probe.Models;
using Hardware.Probe.Services;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;

namespace Hardware.Probe
{
    public class ProbeService : ReactiveObject, IProbeService
    {
        private Timer _samplingTimer;
        private bool _isMonitoring;
        private const int ProbeNodeId = 1006;
        /// <summary>归零 SDO 主索引基址（每通道 +0x10；预设为 0x8002）。</summary>
        private const ushort ProbeZeroSdoIndexBase = 0x8000;
        /// <summary>预设 SDO 主索引基址（每通道 +0x10）。</summary>
        private const ushort ProbePresetSdoIndexBase = 0x8002;
        /// <summary>归零命令 SDO 子索引。</summary>
        private const ushort ProbeZeroSdoSubIndex = 0x01;
        /// <summary>预设值 SDO 子索引。</summary>
        private const ushort ProbePresetSdoSubIndex = 0x03;
        private const ushort ProbeZeroSdoDataLen = 32;
        private const ushort ProbePresetSdoDataLen = 32;
        private const int ProbeZeroTriggerValue = 1;
        private readonly object _lock = new object();
        public IControlCard ControlCard { get; }
        public ObservableCollection<ProbeChannel> Channels { get; } = new ObservableCollection<ProbeChannel>();

        private readonly ConcurrentDictionary<int, double> _currentValues = new ConcurrentDictionary<int, double>();
        public IReadOnlyDictionary<int, double> CurrentValues => _currentValues;

        [Reactive]
        public bool IsInitialized { get; private set; }

        public event EventHandler<EventArgs> InitializationStatusChanged;
        public event EventHandler<ProbeValueChangedEventArgs> ValueChanged;
        public event EventHandler<ZeroCompletedEventArgs> ZeroCompleted;

        private const int ChannelCount = 4;
        /// <summary>单通道读数合理上限（μm），用于拒绝 PDO 溢出脏数据。</summary>
        public const double MaxPlausibleChannelUm = 50000;
        private readonly string[] _channelUnits = { "um", "um", "um", "um" };

        public ProbeService(IControlCard controlCard)
        {
            ControlCard = controlCard;
        }

        public async Task<bool> InitializeAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    lock (_lock)
                    {
                        Channels.Clear();
                        _currentValues.Clear();

                        for (int i = 0; i < ChannelCount; i++)
                        {
                            var channel = new ProbeChannel
                            {
                                Index = i,
                                Unit = _channelUnits[i],
                                CurrentValue = 0,
                                LastValue = 0,
                                IsEnabled = true
                            };
                            Channels.Add(channel);
                            _currentValues[i] = 0;
                        }

                        IsInitialized = true;
                        InitializationStatusChanged?.Invoke(this, EventArgs.Empty);
                    }
                    return true;
                }
                catch (Exception ex)
                {
                    Logs.LogError($"初始化探针服务失败: {ex.Message}");
                    return false;
                }
            });
        }

        public async Task<bool> StartMonitoringAsync()
        {
            if (!IsInitialized)
            {
                await InitializeAsync();
            }

            if (_isMonitoring) return true;

            return await Task.Run(() =>
            {
                try
                {
                    _isMonitoring = true;
                    _samplingTimer = new Timer(OnSamplingTimerTick, null, 0, 100);
                    return true;
                }
                catch (Exception ex)
                {
                    Logs.LogError($"启动监测失败: {ex.Message}");
                    return false;
                }
            });
        }

        /// <summary>停止监测。</summary>
        public async Task<bool> StopMonitoringAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _isMonitoring = false;
                    _samplingTimer?.Dispose();
                    _samplingTimer = null;
                    return true;
                }
                catch (Exception ex)
                {
                    Logs.LogError($"停止监测失败: {ex.Message}");
                    return false;
                }
            });
        }

        private void OnSamplingTimerTick(object state)
        {
            if (!_isMonitoring) return;

            for (int i = 0; i < ChannelCount; i++)
            {
                if (!Channels[i].IsEnabled) continue;

                uint value = 0;
                ushort channelIndex = (ushort)i;
                ControlCard.ReadTxPDO_DataLen((ushort)(channelIndex * 2 + 25), 2, ref value);
                var measuredValue = ApplyChannelReading(i, NormalizeProbeRaw(value));

                Channels[i].UpdateValue(measuredValue);
                _currentValues[i] = Channels[i].CurrentValue;

                ValueChanged?.Invoke(this, new ProbeValueChangedEventArgs
                {
                    ChannelIndex = i,
                    CurrentValue = Channels[i].CurrentValue,
                    Timestamp = DateTime.Now
                });
            }
        }

        public double GetCurrentValue(int channelIndex)
        {
            if (channelIndex >= 0 && channelIndex < Channels.Count)
            {
                return Channels[channelIndex].CurrentValue;
            }
            return 0;
        }

        /// <summary>经 SDO 向探针从站发单通道归零（index=0x8000+ch×0x10）。</summary>
        public async Task<bool> ZeroChannelAsync(int channelIndex)
        {
            if (channelIndex < 0 || channelIndex >= Channels.Count)
                return false;

            if (!IsInitialized)
            {
                Logs.LogError("探针服务未初始化");
                return false;
            }

            var index = (ushort)(ProbeZeroSdoIndexBase + channelIndex * 0x10);

            try
            {
                var writeOk = await ControlCard.WriteSDOAsync(
                    ProbeNodeId, index, ProbeZeroSdoSubIndex, ProbeZeroSdoDataLen, ProbeZeroTriggerValue);

                if (writeOk)
                {
                    await Task.Delay(300);

                    ZeroCompleted?.Invoke(this, new ZeroCompletedEventArgs
                    {
                        ChannelIndex = channelIndex,
                        Timestamp = DateTime.Now
                    });

                    Logs.LogInfo($"通道 {channelIndex} 归零命令发送成功");
                    return true;
                }

                Logs.LogError($"通道 {channelIndex} 归零命令发送失败");
                return false;
            }
            catch (Exception ex)
            {
                Logs.LogError($"归零通道 {channelIndex} 失败: {ex.Message}");
                return false;
            }
        }

        /// <summary>顺序归零全部通道，通道间留 150ms 间隔。</summary>
        public async Task<bool> ZeroAllChannelsAsync()
        {
            bool allSuccess = true;
            for (int i = 0; i < Channels.Count; i++)
            {
                if (!await ZeroChannelAsync(i))
                    allSuccess = false;

                if (i < Channels.Count - 1)
                    await Task.Delay(150);
            }

            return allSuccess;
        }

        public async Task<bool> SetChannelEnabledAsync(int channelIndex, bool enabled)
        {
            return await Task.Run(() =>
            {
                try
                {
                    if (channelIndex < 0 || channelIndex >= Channels.Count)
                        return false;

                    Channels[channelIndex].IsEnabled = enabled;
                    return true;
                }
                catch (Exception ex)
                {
                    Logs.LogError($"设置通道状态失败: {ex.Message}");
                    return false;
                }
            });
        }

        public async Task<bool> SetPresetValueAsync(int channelIndex, int presetValue)
        {
            if (channelIndex < 0 || channelIndex >= Channels.Count)
            {
                Logs.LogError($"SetPresetValue: 无效的通道索引 {channelIndex}");
                return false;
            }

            if (!IsInitialized)
            {
                Logs.LogError("探针服务未初始化");
                return false;
            }

            ushort index = (ushort)(ProbePresetSdoIndexBase + channelIndex * 0x10);
            return await ControlCard.SetSDOAsync(
                ProbeNodeId, index, ProbePresetSdoSubIndex, ProbePresetSdoDataLen, presetValue);
        }

        /// <summary>PDO 原始 uint 转 μm：高位溢出时按 int16 符号还原。</summary>
        public static double NormalizeProbeRaw(uint raw)
        {
            if (raw > 0x7FFF)
                return (short)(raw & 0xFFFF) / 10.0;
            return raw / 10.0;
        }

        /// <summary>越界时保留上次有效读数。</summary>
        private double ApplyChannelReading(int channelIndex, double measuredValue)
        {
            if (double.IsNaN(measuredValue) || measuredValue < 0 || measuredValue > MaxPlausibleChannelUm)
                return Channels[channelIndex].CurrentValue;

            return measuredValue;
        }

        public void Dispose()
        {
            _samplingTimer?.Dispose();
            _samplingTimer = null;
            _isMonitoring = false;
        }
    }
}
