using Application.Run.Operation.Device;
using Application.Run.Operation.WorkFlow;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Windows.Threading;

namespace Application.Run.ViewModels
{
    /// <summary>展示 OperationMeasureContext 预分配入库字段、各阶段预估用时与 FSM 进度箭头。</summary>
    public class FsmPreallocationDialogViewModel : ReactiveObject, IDialogAware
    {
        private readonly OperationDevice _operationDevice;
        private DispatcherTimer _progressTimer;
        private EventHandler<string> _stepSequenceHandler;
        private EventHandler _allocationChangedHandler;
        private int _currentStageIndex = -1;

        public string Title => "FSM 预分配数据";

        [Reactive] public string StatusText { get; set; }
        [Reactive] public string CurrentFsmText { get; set; }
        [Reactive] public string T0Text { get; set; }
        [Reactive] public string TargetThickText { get; set; }
        [Reactive] public string TableThickText { get; set; }
        [Reactive] public string TouchZText { get; set; }
        [Reactive] public string A1Text { get; set; }
        [Reactive] public string A2Text { get; set; }
        [Reactive] public string A3Text { get; set; }
        [Reactive] public string SampleCountText { get; set; }
        [Reactive] public string T2Text { get; set; }
        [Reactive] public string T3Text { get; set; }
        [Reactive] public string Wear2Text { get; set; }
        [Reactive] public string Wear3Text { get; set; }

        /// <summary>各阶段行（含预估用时与进度箭头）。</summary>
        public ObservableCollection<FsmStagePlanRowViewModel> StageRows { get; } =
            new ObservableCollection<FsmStagePlanRowViewModel>();

        public ReactiveCommand<Unit, Unit> RefreshCommand { get; }
        public ReactiveCommand<Unit, Unit> CloseCommand { get; }

        public event Action<IDialogResult> RequestClose;

        public FsmPreallocationDialogViewModel(OperationDevice operationDevice)
        {
            _operationDevice = operationDevice ?? throw new ArgumentNullException(nameof(operationDevice));
            RefreshCommand = ReactiveCommand.Create(LoadFromContext);
            CloseCommand = ReactiveCommand.Create(() => RequestClose?.Invoke(new DialogResult(ButtonResult.OK)));
            LoadFromContext();
        }

        /// <summary>从 MeasureContext 刷新显示。</summary>
        public void LoadFromContext()
        {
            StageRows.Clear();
            _currentStageIndex = -1;
            var ctx = _operationDevice.MeasureContext;
            if (ctx == null || !ctx.PreallocationDone)
            {
                StatusText = "尚未预分配（请先跑完 1stMeasure）。";
                T0Text = "T0 = —";
                TargetThickText = "TargetThick = —";
                TableThickText = "TableThick(CH3) = —";
                TouchZText = "TouchZ = —";
                A1Text = "A1 = —";
                A2Text = "A2 = —";
                A3Text = "A3 = —";
                T2Text = "T2 = —";
                T3Text = "T3 = —";
                Wear2Text = "Wear2 = —";
                Wear3Text = "Wear3 = —";
                SampleCountText = $"有效片厚点数 = {ctx?.ThickSampleCount ?? 0}（期望 18）";
                UpdateProgressHighlight();
                return;
            }

            StatusText = GetWearStatusText(ctx.WearRevision);

            T0Text = $"T0 = {ctx.T0:F2} um";
            TargetThickText = $"TargetThick = {ctx.TargetThick:F2} um";
            TableThickText = $"TableThick(CH3) = {ctx.TableThick:F2} um";
            TouchZText = ctx.WearRevision > 0
                ? $"TouchZ(当前，含 Wear) = {ctx.TouchZ:F2} um"
                : $"TouchZ(标定) = {ctx.TouchZ:F2} um";
            A1Text = $"A1 = {ctx.A1:F2} um";
            A2Text = $"A2 = {ctx.A2:F2} um";
            A3Text = $"A3 = {ctx.A3:F2} um";
            T2Text = ctx.T2 > 0 ? $"T2 = {ctx.T2:F2} um" : "T2 = —";
            T3Text = ctx.T3 > 0 ? $"T3 = {ctx.T3:F2} um" : "T3 = —";
            Wear2Text = ctx.WearRevision >= 1 ? $"Wear2 = {ctx.Wear2:F2} um" : "Wear2 = —";
            Wear3Text = ctx.WearRevision >= 2 ? $"Wear3 = {ctx.Wear3:F2} um" : "Wear3 = —";
            SampleCountText = $"有效片厚点数 = {ctx.ThickSampleCount}（期望 18）";

            foreach (var plan in ctx.StagePlans)
                StageRows.Add(new FsmStagePlanRowViewModel(plan));

            UpdateProgressHighlight();
        }

        private static string GetWearStatusText(int wearRevision)
        {
            switch (wearRevision)
            {
                case 0:
                    return "R1 预分配已入库（2nd/3rd 为 preview，测高2/3 后将 Wear 重算）。";
                case 1:
                    return "Wear2 已重算 2nd 位点（ThirdZ 仍为 preview，测高3 后终算）。";
                case 2:
                    return "Wear3 已重算 3rd/Escape 终值位点。";
                default:
                    return "已入库（内存 MeasureContext）。";
            }
        }

        public bool CanCloseDialog() => true;

        public void OnDialogClosed()
        {
            StopProgressTimer();
            if (_stepSequenceHandler != null)
            {
                _stepSequenceHandler = null;
            }

            if (_allocationChangedHandler != null)
            {
                _operationDevice.MeasureAllocationChanged -= _allocationChangedHandler;
                _allocationChangedHandler = null;
            }
        }

        public void OnDialogOpened(IDialogParameters parameters)
        {
            LoadFromContext();
            _stepSequenceHandler = (_, __) => UpdateProgressHighlight();
            _allocationChangedHandler = (_, __) => ScheduleLoadFromContext();
            _operationDevice.MeasureAllocationChanged += _allocationChangedHandler;
            StartProgressTimer();
            UpdateProgressHighlight();
        }

        /// <summary>FSM 后台线程触发，切回 UI 线程刷新坐标。</summary>
        private void ScheduleLoadFromContext()
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
            {
                LoadFromContext();
                return;
            }

            dispatcher.BeginInvoke(new Action(LoadFromContext));
        }

        private void StartProgressTimer()
        {
            StopProgressTimer();
            _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            _progressTimer.Tick += OnProgressTimerTick;
            _progressTimer.Start();
        }

        private void StopProgressTimer()
        {
            if (_progressTimer == null)
                return;
            _progressTimer.Tick -= OnProgressTimerTick;
            _progressTimer.Stop();
            _progressTimer = null;
        }

        private void OnProgressTimerTick(object sender, EventArgs e) => UpdateProgressHighlight();

        /// <summary>根据 CurrentFsmFullState 更新顶部状态与红色箭头位置。</summary>
        private void UpdateProgressHighlight()
        {
           // //CurrentFsmText = string.IsNullOrEmpty(fullState) ? "—" : fullState;

           //// var stageLabel = OperationFsmStageMapper.MapToStageLabel(fullState);
           // var newIndex = -1;
           // if (!string.IsNullOrEmpty(stageLabel))
           // {
           //     for (var i = 0; i < StageRows.Count; i++)
           //     {
           //         if (OperationFsmStageMapper.RowMatchesStage(StageRows[i].Label, stageLabel))
           //         {
           //             newIndex = i;
           //             break;
           //         }
           //     }
           // }

           // if (newIndex == _currentStageIndex)
           //     return;

           // if (_currentStageIndex >= 0 && _currentStageIndex < StageRows.Count)
           //     StageRows[_currentStageIndex].IsCurrent = false;

           // _currentStageIndex = newIndex;

           // if (_currentStageIndex >= 0 && _currentStageIndex < StageRows.Count)
           //     StageRows[_currentStageIndex].IsCurrent = true;
        }
    }
}
