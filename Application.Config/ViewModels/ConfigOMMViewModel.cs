using Hardware.Probe.Services;
using Hardware.Probe.Events;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Reactive.Concurrency;
using System.Reactive;
using System.Threading.Tasks;

namespace Application.Config.ViewModels
{
    public class ConfigOMMViewModel : ReactiveObject
    {
        private readonly IProbeService _probeService;
        private DateTime _statusLockUntil = DateTime.MinValue;

        public IProbeService ProbeService => _probeService;

        [Reactive]
        public string ConnectionStatus { get; set; }

        [Reactive]
        public bool IsBusy { get; set; }

        public ReactiveCommand<int, Unit> SetPresetCommand { get; }
        public ReactiveCommand<int, Unit> ZeroChannelCommand { get; }
        public ReactiveCommand<Unit, Unit> ZeroAllChannelsCommand { get; }

        private bool IsStatusLocked => DateTime.UtcNow < _statusLockUntil;

        public ConfigOMMViewModel(IProbeService probeService)
        {
            _probeService = probeService;

            ZeroChannelCommand = ReactiveCommand.CreateFromTask<int>(async (channelIndex) =>
            {
                await ZeroChannelAsync(channelIndex);
            });

            ZeroAllChannelsCommand = ReactiveCommand.CreateFromTask(async () =>
            {
                await ZeroAllChannelsAsync();
            });

            _probeService.ValueChanged += OnValueChanged;
            _probeService.ZeroCompleted += OnZeroCompleted;
            _probeService.InitializationStatusChanged += OnInitStatusChanged;

            ConnectionStatus = _probeService.IsInitialized ? "探针已就绪" : "探针未就绪";

            SetPresetCommand = ReactiveCommand.CreateFromTask<int>(SetPresetAsync);
        }

        private void OnValueChanged(object sender, ProbeValueChangedEventArgs e)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                if (IsBusy || IsStatusLocked)
                    return;

                ConnectionStatus = $"通道{e.ChannelIndex} 值更新: {e.CurrentValue:F3}";
            });
        }

        private void OnZeroCompleted(object sender, ZeroCompletedEventArgs e)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                if (IsBusy || IsStatusLocked)
                    return;

                ConnectionStatus = $"通道{e.ChannelIndex} 归零完成";
            });
        }

        private void OnInitStatusChanged(object sender, EventArgs e)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                if (IsStatusLocked)
                    return;

                ConnectionStatus = _probeService.IsInitialized ? "探针已就绪" : "探针未就绪";
            });
        }

        private void LockStatusForSeconds(double seconds)
        {
            _statusLockUntil = DateTime.UtcNow.AddSeconds(seconds);
        }

        private static string FormatChannelSnapshot(IProbeService probeService)
        {
            if (probeService.Channels.Count < 4)
                return string.Empty;

            var c = probeService.Channels;
            return $"CH0={c[0].CurrentValue:F1} CH1={c[1].CurrentValue:F1} " +
                   $"CH2={c[2].CurrentValue:F1} CH3={c[3].CurrentValue:F1}";
        }

        private async Task ZeroChannelAsync(int channelIndex)
        {
            IsBusy = true;
            try
            {
                var before = FormatChannelSnapshot(_probeService);
                bool success = await _probeService.ZeroChannelAsync(channelIndex);
                var after = FormatChannelSnapshot(_probeService);

                ConnectionStatus = success
                    ? $"通道{channelIndex} 归零完成 | 前:{before} → 后:{after}"
                    : $"通道{channelIndex} 归零失败 | 前:{before} → 后:{after}";

                LockStatusForSeconds(3);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ZeroAllChannelsAsync()
        {
            IsBusy = true;
            try
            {
                var before = FormatChannelSnapshot(_probeService);
                bool success = await _probeService.ZeroAllChannelsAsync();
                var after = FormatChannelSnapshot(_probeService);

                ConnectionStatus = success
                    ? $"全部通道归零完成 | 前:{before} → 后:{after}"
                    : $"全部通道归零失败 | 前:{before} → 后:{after}";

                LockStatusForSeconds(3);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task SetPresetAsync(int channelIndex)
        {
            if (channelIndex < 0 || channelIndex >= ProbeService.Channels.Count) return;
            IsBusy = true;
            try
            {
                int presetValue = ProbeService.Channels[channelIndex].PresetValue;
                bool success = await _probeService.SetPresetValueAsync(channelIndex, presetValue);
                ConnectionStatus = success
                    ? $"通道{channelIndex} 预设值 {presetValue} 设置成功"
                    : $"通道{channelIndex} 预设值设置失败";
                LockStatusForSeconds(3);
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
