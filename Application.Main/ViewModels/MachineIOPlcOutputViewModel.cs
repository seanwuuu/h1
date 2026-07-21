using Application.PLC.Interfaces;
using Application.Share.Run.GlobalMode;
using Application.Workflow.Interfaces;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Windows;
using System.Windows.Threading;

namespace Application.Main.ViewModels
{
    /// <summary>Machine IO 尾页：Grindler OPC OUT（PC→PLC，可写联调）。</summary>
    public class MachineIOPlcOutputViewModel : ReactiveObject
    {
        private const int PollMs = 500;
        private readonly IPlcService _plc;
        private readonly IWorkflowService _workflow;
        private readonly DispatcherTimer _timer;

        public ObservableCollection<MachineIOPlcSignalItem> Signals { get; } =
            new ObservableCollection<MachineIOPlcSignalItem>();

        [Reactive] public string ConnectionStatus { get; set; }
        [Reactive] public bool IsPlcConnected { get; set; }
        [Reactive] public bool CanWrite { get; set; }
        [Reactive] public string WriteHint { get; set; }

        public ReactiveCommand<MachineIOPlcSignalItem, Unit> WriteOnCommand { get; }
        public ReactiveCommand<MachineIOPlcSignalItem, Unit> WriteOffCommand { get; }

        public MachineIOPlcOutputViewModel(IPlcService plcService, IWorkflowService workflow)
        {
            _plc = plcService;
            _workflow = workflow;

            foreach (var def in MachineIOPlcSignalCatalog.Outputs)
            {
                Signals.Add(new MachineIOPlcSignalItem
                {
                    Index = def.Index,
                    Name = def.Name,
                    Label = def.Label,
                    IsOutput = true,
                    Prefix = $"[PLC OUT{def.Index:D2}]",
                    StatusText = "—"
                });
            }

            WriteOnCommand = ReactiveCommand.CreateFromTask<MachineIOPlcSignalItem>(item => WriteAsync(item, true));
            WriteOffCommand = ReactiveCommand.CreateFromTask<MachineIOPlcSignalItem>(item => WriteAsync(item, false));

            _plc.ConnectionStatusChanged += (_, e) =>
            {
                IsPlcConnected = e.IsConnected;
                ConnectionStatus = e.Message;
                UpdateCanWrite();
            };
            IsPlcConnected = _plc.IsConnected;
            ConnectionStatus = _plc.IsConnected ? "OPC 已连接" : "OPC 未连接";
            UpdateCanWrite();

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(PollMs) };
            _timer.Tick += (_, __) =>
            {
                UpdateCanWrite();
                RefreshFromCache();
            };
            _timer.Start();
            RefreshFromCache();
        }

        private void UpdateCanWrite()
        {
            var mode = _workflow?.GlobalModeController?.CurrentMode ?? GlobalMode.Idle;
            var auto = mode == GlobalMode.Auto;
            CanWrite = _plc.IsConnected && !auto;
            WriteHint = !_plc.IsConnected
                ? "OPC 未连接，禁止写 OUT"
                : auto
                    ? "Auto 运行中，禁止手写 OPC OUT（避免与流程握手冲突）"
                    : "可手写 OUT（PC→PLC），与机台 Y 点无关";
        }

        /// <summary>从缓存刷新 OUT 显示。</summary>
        private void RefreshFromCache()
        {
            IsPlcConnected = _plc.IsConnected;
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

        private async System.Threading.Tasks.Task WriteAsync(MachineIOPlcSignalItem item, bool value)
        {
            UpdateCanWrite();
            if (!CanWrite)
            {
                MessageBox.Show(WriteHint, "Grindler OPC", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (item == null || !item.IsConfigured)
            {
                MessageBox.Show($"变量未配置: {item?.Name}", "Grindler OPC", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var ok = await _plc.WriteVariableAsync(item.Name, value);
                if (ok)
                {
                    Logs.LogInfo($"[PlcIoUi] WriteOut {item.Prefix} {item.Name}={value}");
                    ConnectionStatus = $"{item.Prefix} 写入成功 {value}";
                    RefreshFromCache();
                }
                else
                {
                    ConnectionStatus = $"{item.Prefix} 写入失败";
                    MessageBox.Show($"{item.Prefix} 写入失败", "Grindler OPC", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                Logs.LogError($"[PlcIoUi] WriteOut异常 {item.Name}: {ex.Message}");
                ConnectionStatus = $"{item.Prefix} 写入异常";
                MessageBox.Show($"写入异常: {ex.Message}", "Grindler OPC", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
