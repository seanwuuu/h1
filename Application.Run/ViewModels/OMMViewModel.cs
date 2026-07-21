using Application.Share.Models;
using Hardware.Probe.Events;
using Hardware.Probe.Services;
using Logger;
using Prism.Events;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Concurrency;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Application.Run.ViewModels
{
   
   
    public class OMMViewModel : ReactiveObject
    {


        public IEventAggregator EventAggregator { get; }

        public ICommand ProbeActionCommand { get; }

        public ICommand ExecuteAllMeasuresCommand { get; }


        private readonly IProbeService _probeService;

        public IProbeService ProbeService => _probeService;

        [Reactive]
        public string ConnectionStatus { get; set; }

        [Reactive]
        public bool IsBusy { get; set; }

        [Reactive]
        public string MeasurePosition { get; set; }

        [Reactive]
        public string ZUpOffset { get; set; }

        [Reactive]
        public string BlowTimeMs { get; set; }

        [Reactive]
        public string BlowGapTimeMs { get; set; }

        [Reactive]
        public string BlowCount { get; set; }

        [Reactive]
        public string MeasureTimeMs { get; set; }

        [Reactive]
        public string ZeroSetTolerance { get; set; }

        [Reactive]
        public string Probe0Value { get; set; } = "";

        [Reactive]
        public string Probe1Value { get; set; } = "";

        [Reactive]
        public string Probe2Value { get; set; } = "";

        [Reactive]
        public string Probe3Value { get; set; } = "";

        [Reactive]
        public string TotalGapValue { get; set; } = "";

        [Reactive]
        public bool IsLiveValue { get; set; }

        [Reactive]
        public string MinimumValue { get; set; } = "0";

        [Reactive]
        public string MaximumValue { get; set; } = "0";

        [Reactive]
        public string AverageValue { get; set; } = "0";

        [Reactive]
        public string WheelZSafetyOffset { get; set; }

        [Reactive]
        public string WheelZMoveSpeed { get; set; }

        [Reactive]
        public bool StopWheelSpindleInMeasuring { get; set; }

        [Reactive]
        public bool IsDoorView { get; set; }

        [Reactive]
        public string DoorSafetyPosition { get; set; } = "0";

        [Reactive]
        public string WheelJogValue { get; set; } = "";

        [Reactive]
        public string DressJogValue { get; set; } = "";

        [Reactive]
        public string OmmJogValue { get; set; } = "";

        public ObservableCollection<OmmGrindingRow> GrindingRows { get; } = new ObservableCollection<OmmGrindingRow>();

        public ObservableCollection<OmmOriginEntry> OriginEntries { get; } = new ObservableCollection<OmmOriginEntry>();

        public ReactiveCommand<int, Unit> SetPresetCommand { get; }


        public ReactiveCommand<int, Unit> ZeroChannelCommand { get; }
        public ReactiveCommand<Unit, Unit> ZeroAllChannelsCommand { get; }
        public ReactiveCommand<Unit, Unit> SelectOriginTabCommand { get; }
        public ReactiveCommand<Unit, Unit> SelectDoorTabCommand { get; }

        public OMMViewModel(IProbeService probeService,
                            IEventAggregator eventAggregator)
        {
            _probeService = probeService;

            EventAggregator = eventAggregator;

            ProbeActionCommand = ReactiveCommand.Create<string>(direction => ExecuteProbe(direction));

            ExecuteAllMeasuresCommand = ReactiveCommand.Create(OnExecuteAllMeasuresCommand);


            ZeroChannelCommand = ReactiveCommand.CreateFromTask<int>(async (channelIndex) =>
            {
                await ZeroChannelAsync(channelIndex);
            });

            ZeroAllChannelsCommand = ReactiveCommand.CreateFromTask(async () =>
            {
                await ZeroAllChannelsAsync();
            });

            // 订阅探针服务事件
            _probeService.ValueChanged += OnValueChanged;
            _probeService.ZeroCompleted += OnZeroCompleted;
            _probeService.InitializationStatusChanged += OnInitStatusChanged;

            // 初始状态
            ConnectionStatus = _probeService.IsInitialized ? "探针已就绪" : "探针未就绪";

            SetPresetCommand = ReactiveCommand.CreateFromTask<int>(SetPresetAsync);

            SelectOriginTabCommand = ReactiveCommand.Create(() => { IsDoorView = false; });
            SelectDoorTabCommand = ReactiveCommand.Create(() => { IsDoorView = true; });

            this.WhenAnyValue(x => x.IsLiveValue)
                .Subscribe(live =>
                {
                    if (live)
                        SyncProbeValuesFromService();
                });

            SeedPlaceholderData();
        }


        private void OnExecuteAllMeasuresCommand()
        {
            Logs.LogInfo("OMMViewModel: 发布执行所有测量步骤请求");

            var stepName = "ManualAllMeasure";

            Logs.LogInfo($"OMMViewModel: 发布执行测量步骤: {stepName}");
            EventAggregator.GetEvent<ExecuteMeasureStepEvent>().Publish(stepName);
        }


        private void ExecuteProbe(string direction)
        {
            if (string.IsNullOrEmpty(direction))
            {
                Logs.LogWarning("探针方向参数为空");
                return;
            }

            if (direction == "Down")
            {
                
                Logs.LogInfo("OMM发布执行探针下降(伸出)命令");
                EventAggregator.GetEvent<ProbeActionRequestEvent>().Publish("Down");
            }
            else if (direction == "Up")
            {
               
                Logs.LogInfo("OMM发布执行探针上升(缩回)命令");
                EventAggregator.GetEvent<ProbeActionRequestEvent>().Publish("Up");
            }
            else
            {
                Logs.LogWarning($"未知的探针方向参数: {direction}");
            }
        }


        private void SeedPlaceholderData()
        {
            GrindingRows.Add(new OmmGrindingRow
            {
                Item = "Probe1",
                P11 = "0",
                P12 = "0",
                P21 = "0",
                P22 = "0",
                P31 = "0",
                P32 = "0"
            });
            GrindingRows.Add(new OmmGrindingRow
            {
                Item = "Probe2",
                P11 = "0",
                P12 = "0",
                P21 = "0",
                P22 = "0",
                P31 = "0",
                P32 = "0"
            });
            GrindingRows.Add(new OmmGrindingRow
            {
                Item = "Probe3",
                P11 = "0",
                P12 = "0",
                P21 = "0",
                P22 = "0",
                P31 = "0",
                P32 = "0"
            });

            OriginEntries.Add(new OmmOriginEntry { No = 1, Angle = -1.4, Move = 0, Probe1 = 1051, Probe2 = 1048, Probe3 = 1044 });
            OriginEntries.Add(new OmmOriginEntry { No = 2, Angle = 120.8, Move = 0, Probe1 = 1050, Probe2 = 1047, Probe3 = 1043 });
            OriginEntries.Add(new OmmOriginEntry { No = 3, Angle = 241.0, Move = 0, Probe1 = 1049, Probe2 = 1046, Probe3 = 1042 });
        }

        private void OnValueChanged(object sender, ProbeValueChangedEventArgs e)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                if (IsLiveValue)
                    UpdateProbeDisplay(e.ChannelIndex, e.CurrentValue);

                ConnectionStatus = $"通道{e.ChannelIndex} 值更新: {e.CurrentValue:F3}";
            });
        }

        private void UpdateProbeDisplay(int channelIndex, double value)
        {
            var text = value.ToString("F0");
            switch (channelIndex)
            {
                case 0: Probe0Value = text; break;
                case 1: Probe1Value = text; break;
                case 2: Probe2Value = text; break;
                case 3: Probe3Value = text; break;
            }
        }

        private void SyncProbeValuesFromService()
        {
            if (_probeService.Channels.Count > 0)
                UpdateProbeDisplay(0, _probeService.Channels[0].CurrentValue);
            if (_probeService.Channels.Count > 1)
                UpdateProbeDisplay(1, _probeService.Channels[1].CurrentValue);
            if (_probeService.Channels.Count > 2)
                UpdateProbeDisplay(2, _probeService.Channels[2].CurrentValue);
            if (_probeService.Channels.Count > 3)
                UpdateProbeDisplay(3, _probeService.Channels[3].CurrentValue);
        }

        private void OnZeroCompleted(object sender, ZeroCompletedEventArgs e)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                ConnectionStatus = $"通道{e.ChannelIndex} 归零完成";
            });
        }

        private void OnInitStatusChanged(object sender, EventArgs e)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                ConnectionStatus = _probeService.IsInitialized ? "探针已就绪" : "探针未就绪";
                if (IsLiveValue)
                    SyncProbeValuesFromService();
            });
        }

        private async Task ZeroChannelAsync(int channelIndex)
        {
            IsBusy = true;
            try
            {
                bool success = await _probeService.ZeroChannelAsync(channelIndex);
                if (!success)
                    ConnectionStatus = $"通道{channelIndex} 归零失败";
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
                bool success = await _probeService.ZeroAllChannelsAsync();
                ConnectionStatus = success
                    ? "全部通道归零完成"
                    : "全部通道归零失败";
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
                ConnectionStatus = success ? $"通道{channelIndex} 预设值 {presetValue} 设置成功" : $"通道{channelIndex} 预设值设置失败";
            }
            finally
            {
                IsBusy = false;
            }
        }


    }

    public class OmmGrindingRow
    {
        public string Item { get; set; }
        public string P11 { get; set; }
        public string P12 { get; set; }
        public string P21 { get; set; }
        public string P22 { get; set; }
        public string P31 { get; set; }
        public string P32 { get; set; }
    }

    public class OmmOriginEntry
    {
        public int No { get; set; }
        public double Angle { get; set; }
        public double Move { get; set; }
        public double Probe1 { get; set; }
        public double Probe2 { get; set; }
        public double Probe3 { get; set; }
    }

}
