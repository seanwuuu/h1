using Hardware.Probe.Events;
using Hardware.Probe.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Probe.Services
{
    public interface IProbeService : IDisposable
    {
        /// <summary>
        /// 是否已初始化
        /// </summary>
        bool IsInitialized { get; }

        /// <summary>
        /// 通道集合
        /// </summary>
        ObservableCollection<ProbeChannel> Channels { get; }

        /// <summary>
        /// 所有通道的当前值字典
        /// </summary>
        IReadOnlyDictionary<int, double> CurrentValues { get; }

        /// <summary>
        /// 初始化状态变化事件
        /// </summary>
        event EventHandler<EventArgs> InitializationStatusChanged;

        /// <summary>
        /// 值变化事件
        /// </summary>
        event EventHandler<ProbeValueChangedEventArgs> ValueChanged;

        /// <summary>
        /// 归零完成事件
        /// </summary>
        event EventHandler<ZeroCompletedEventArgs> ZeroCompleted;

        /// <summary>
        /// 初始化探针服务
        /// </summary>
        Task<bool> InitializeAsync();

        /// <summary>
        /// 启动监测
        /// </summary>
        Task<bool> StartMonitoringAsync();

        /// <summary>
        /// 停止监测
        /// </summary>
        Task<bool> StopMonitoringAsync();

        /// <summary>
        /// 获取指定通道的当前值
        /// </summary>
        double GetCurrentValue(int channelIndex);

        /// <summary>
        /// 归零指定通道
        /// </summary>
        Task<bool> ZeroChannelAsync(int channelIndex);

        /// <summary>
        /// 归零所有通道
        /// </summary>
        Task<bool> ZeroAllChannelsAsync();

        /// <summary>
        /// 设置通道启用/禁用
        /// </summary>
        Task<bool> SetChannelEnabledAsync(int channelIndex, bool enabled);

        Task<bool> SetPresetValueAsync(int channelIndex, int presetValue);
    }
}
