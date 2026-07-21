using Application.PLC.Interfaces;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.ObjectModel;
using System.Windows.Threading;

namespace Application.Main.ViewModels
{
    /// <summary>Machine IO 尾页：Grindler OPC IN（PLC→PC，只读联调）。</summary>
    public class MachineIOPlcInputViewModel : ReactiveObject
    {
        private const int PollMs = 500;
        private readonly IPlcService _plc;
        private readonly DispatcherTimer _timer;

        public ObservableCollection<MachineIOPlcSignalItem> Signals { get; } =
            new ObservableCollection<MachineIOPlcSignalItem>();

        [Reactive] public string ConnectionStatus { get; set; }
        [Reactive] public bool IsPlcConnected { get; set; }

        public MachineIOPlcInputViewModel(IPlcService plcService)
        {
            _plc = plcService;
            foreach (var def in MachineIOPlcSignalCatalog.Inputs)
            {
                Signals.Add(new MachineIOPlcSignalItem
                {
                    Index = def.Index,
                    Name = def.Name,
                    Label = def.Label,
                    IsOutput = false,
                    Prefix = $"[PLC IN{def.Index:D2}]",
                    StatusText = "—"
                });
            }

            _plc.ConnectionStatusChanged += (_, e) =>
            {
                IsPlcConnected = e.IsConnected;
                ConnectionStatus = e.Message;
            };
            IsPlcConnected = _plc.IsConnected;
            ConnectionStatus = _plc.IsConnected ? "OPC 已连接" : "OPC 未连接";

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(PollMs) };
            _timer.Tick += (_, __) => RefreshFromCache();
            _timer.Start();
            RefreshFromCache();
        }

        /// <summary>从 IPlcService 缓存刷新 IN 显示（不读机台 DI）。</summary>
        private void RefreshFromCache()
        {
            IsPlcConnected = _plc.IsConnected;
            if (!_plc.IsConnected)
                ConnectionStatus = "OPC 未连接（非机台IO）";

            foreach (var item in Signals)
            {
                var configured = _plc.HasVariable(item.Name);
                item.IsConfigured = configured;
                if (!configured)
                {
                    item.IsValid = false;
                    item.Value = false;
                    item.StatusText = "未配置";
                    continue;
                }

                var v = _plc.GetVariable(item.Name);
                if (v == null || !v.IsValid)
                {
                    item.IsValid = false;
                    item.Value = false;
                    item.StatusText = "无效";
                    continue;
                }

                item.IsValid = true;
                item.Value = v.GetBool();
                item.StatusText = item.Value ? "True" : "False";
            }
        }
    }
}
