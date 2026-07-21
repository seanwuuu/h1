using Application.Run.SelfGrind.Models;
using Application.Run.SelfGrind.Services;
using Hardware.ControlCard.Base;
using Hardware.Inventer.Base;
using Logger;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Globalization;
using System.Reactive;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Application.Run.SelfGrind.ViewModels
{
    public class SelfGrindDebugViewModel : ReactiveObject, IDebugTableRepairWorkflowProgress, IDialogAware
    {
        private readonly ITableRepairWorkflow _tableRepairWorkflow;
        private readonly IControlCard _controlCard;
        private readonly IInventerService _inventerService;
        private readonly CompositeDisposable _disposables = new CompositeDisposable();

        private CancellationTokenSource _workflowCts;
        private SelfGrindConfig _config = new SelfGrindConfig();
        private double _calibrationA;
        private double _calibrationB;
        private double _grindAmount;
        private bool _isUpdatingLinkage;
        private TableRepairWorkflowStep? _pendingNextStep;
        private double _segmentStartUm;
        private double _phaseTargetUm;
        private double _phaseSpeedUmS;
        private double _sparkOutTotalSeconds;
        private double _sparkOutElapsedSeconds;
        private string _lastWorkflowError;

        [Reactive] public string Title { get; set; } = "研磨机 - 调试界面";
        [Reactive] public string CurrentStep { get; set; } = "rapid";
        [Reactive] public string CurrentStepDescription { get; set; } = "快速定位到研磨起始位置";
        [Reactive] public double CurrentStepProgress { get; set; }
        [Reactive] public string CurrentStepPercent { get; set; } = "0%";
        [Reactive] public string TargetPosition { get; set; } = "0.000 um";
        [Reactive] public string CurrentPosition { get; set; } = "0.000 um";
        [Reactive] public string RemainingTime { get; set; } = "00:00:00";
        [Reactive] public string SpindleSpeed { get; set; } = "0 rpm";
        [Reactive] public string DebugTargetPosition { get; set; } = "0";
        [Reactive] public string DebugTargetSpeed { get; set; } = "0";
        [Reactive] public string DebugTargetTime { get; set; } = "0";
        [Reactive] public string FooterStatus { get; set; } = "调试模式";
        [Reactive] public string StartPauseButtonText { get; set; } = "开始";
        [Reactive] public string StartPauseIconKind { get; set; } = "Play";
        [Reactive] public Brush CurrentStepBrush { get; set; }
        [Reactive] public SelfGrindSessionState SessionState { get; set; } = SelfGrindSessionState.Idle;

        [Reactive] public bool AwaitingPhaseAck { get; set; }

        [Reactive] public double RapidOverviewProgress { get; set; }
        [Reactive] public double SafetyOverviewProgress { get; set; }
        [Reactive] public double GrindOverviewProgress { get; set; }
        [Reactive] public double SparkOutOverviewProgress { get; set; }
        [Reactive] public double EscapeOverviewProgress { get; set; }

        public ICommand ToggleRunCommand { get; }
        public ICommand FastForwardCommand { get; }
        public ICommand StopCommand { get; }
        public ICommand CloseCommand { get; }

        public event Action<IDialogResult> RequestClose;

        public SelfGrindDebugViewModel(
            ITableRepairWorkflow tableRepairWorkflow,
            IControlCard controlCard,
            IInventerService inventerService)
        {
            _tableRepairWorkflow = tableRepairWorkflow;
            _controlCard = controlCard;
            _inventerService = inventerService;
            CurrentStepBrush = CreateBrush("#2E8BFF");

            var canToggleRun = this.WhenAnyValue(
                x => x.SessionState,
                x => x.AwaitingPhaseAck,
                (state, awaiting) => !awaiting
                    && state != SelfGrindSessionState.Completed);

            ToggleRunCommand = ReactiveCommand.CreateFromTask(ToggleRunAsync, canToggleRun);

            var canRunActions = this.WhenAnyValue(x => x.SessionState)
                .Select(state => state == SelfGrindSessionState.Running);

            FastForwardCommand = ReactiveCommand.CreateFromTask(FastForwardAsync, canRunActions);

            var canStop = this.WhenAnyValue(x => x.SessionState)
                .Select(state => state == SelfGrindSessionState.Running
                    || state == SelfGrindSessionState.Paused);

            StopCommand = ReactiveCommand.CreateFromTask(StopAsync, canStop);
            CloseCommand = ReactiveCommand.CreateFromTask(CloseAsync);

            this.WhenAnyValue(x => x.DebugTargetPosition, x => x.DebugTargetSpeed, x => x.DebugTargetTime)
                .Subscribe(_ => UpdateDebugTargetLinkage())
                .DisposeWith(_disposables);

            Observable.Interval(TimeSpan.FromMilliseconds(200))
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(_ => UpdateFooterStatus())
                .DisposeWith(_disposables);
        }

        public void ReportWorkflowError(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            _lastWorkflowError = message;
            Logs.LogError($"[SelfGrind-Debug] {message}");
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                MessageBox.Show(
                    message,
                    Title,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            });
        }

        public bool CanCloseDialog() => true;

        public void OnDialogClosed()
        {
            _disposables.Dispose();
            _workflowCts?.Cancel();
            _workflowCts = null;
        }

        public void OnDialogOpened(IDialogParameters parameters)
        {
            _calibrationA = parameters.GetValue<double>("A");
            _calibrationB = parameters.GetValue<double>("B");
            _grindAmount = parameters.GetValue<double>("GrindAmount");
            _config = parameters.GetValue<SelfGrindConfig>("Config") ?? new SelfGrindConfig();
            ClearDebugTargetInputs();
            ResetOverviewProgress();
            _pendingNextStep = TableRepairWorkflowStep.Rapid;
            SessionState = SelfGrindSessionState.Idle;
            _lastWorkflowError = null;
            StartPauseButtonText = "开始";
            StartPauseIconKind = "Play";
            ApplyStepPresentation(TableRepairWorkflowStep.Rapid, 0);
            UpdateLiveDisplay(GetWheelPosition(), _inventerService.CurrentFrequency / 0.04);
        }

        public void ReportPhase(string phase)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                var step = MapPhaseToStep(phase);
                if (step.HasValue)
                {
                    if (step.Value == TableRepairWorkflowStep.SparkOut)
                    {
                        _sparkOutElapsedSeconds = 0;
                        if (TryParseValue(DebugTargetTime, out var seconds) && seconds > 0)
                        {
                            _sparkOutTotalSeconds = seconds;
                        }
                        else
                        {
                            _sparkOutTotalSeconds = _config.SparkOutSeconds > 0 ? _config.SparkOutSeconds : 20;
                        }
                    }

                    ApplyStepPresentation(step.Value, CurrentStepProgress);
                }
            });
        }

        public void ReportTelemetry(
            double wheelPositionUm,
            double wheelRpm,
            double tableRpm,
            double wheelOverloadPercent,
            double tableOverloadPercent)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                UpdateLiveDisplay(wheelPositionUm, wheelRpm);
                UpdateRemainingTime(wheelPositionUm);
            });
        }

        public void ReportProgress(double timeProgress, double processProgress)
        {
        }

        public void ReportStartPosition(double startPositionUm)
        {
        }

        public void ReportEndPosition(double endPositionUm)
        {
        }

        public void ReportOverloadAlert(bool wheelExceeded, bool tableExceeded)
        {
        }

        public void ClearOverloadAlert()
        {
        }

        public void ReportDebugPhaseProgress(
            TableRepairWorkflowStep step,
            double phaseProgressPercent,
            double targetUm,
            double segmentStartUm)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                _segmentStartUm = segmentStartUm;
                _phaseTargetUm = targetUm;
                CurrentStepProgress = Math.Min(100, Math.Max(0, phaseProgressPercent));
                CurrentStepPercent = $"{CurrentStepProgress:F0}%";
                TargetPosition = $"{targetUm:F3} um";
                ApplyStepPresentation(step, CurrentStepProgress);

                if (step == TableRepairWorkflowStep.SparkOut && _sparkOutTotalSeconds > 0)
                {
                    _sparkOutElapsedSeconds = _sparkOutTotalSeconds * CurrentStepProgress / 100d;
                }
            });
        }

        public void ReportPhaseCompleted(TableRepairWorkflowStep completedStep)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                MarkOverviewComplete(completedStep);
                CurrentStepProgress = 100;
                CurrentStepPercent = "100%";
                AwaitingPhaseAck = true;
                StartPauseButtonText = "开始";
                StartPauseIconKind = "Play";
                SessionState = SelfGrindSessionState.Paused;

                var label = StepLabel(completedStep);
                MessageBox.Show(
                    $"{label} 已结束",
                    Title,
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                ClearDebugTargetInputs();
                AwaitingPhaseAck = false;
                _pendingNextStep = completedStep + 1;

                if (completedStep == TableRepairWorkflowStep.Escape)
                {
                    SessionState = SelfGrindSessionState.Completed;
                    StartPauseButtonText = "开始";
                    StartPauseIconKind = "Play";
                    _ = FinishDebugWorkflowAsync();
                    return;
                }

                if (_pendingNextStep.HasValue)
                {
                    ApplyStepPresentation(_pendingNextStep.Value, 0);
                }
            });
        }

        private async Task ToggleRunAsync()
        {
            if (SessionState == SelfGrindSessionState.Failed)
            {
                SessionState = SelfGrindSessionState.Idle;
                _lastWorkflowError = null;
            }

            if (SessionState == SelfGrindSessionState.Running)
            {
                Logs.LogInfo("[SelfGrind-Debug] ToggleRun: pause requested");
                await _tableRepairWorkflow.RequestPauseAsync();
                SessionState = SelfGrindSessionState.Paused;
                StartPauseButtonText = "开始";
                StartPauseIconKind = "Play";
                return;
            }

            if (SessionState == SelfGrindSessionState.Paused)
            {
                Logs.LogInfo(
                    $"[SelfGrind-Debug] ToggleRun: resume step={_pendingNextStep} IsActive={_tableRepairWorkflow.IsActive} WfPaused={_tableRepairWorkflow.IsPaused}");

                if (!_tableRepairWorkflow.IsActive)
                {
                    ShowWorkflowError("后台流程已结束，请关闭调试界面后重新打开。");
                    SessionState = SelfGrindSessionState.Idle;
                    StartPauseButtonText = "开始";
                    StartPauseIconKind = "Play";
                    return;
                }

                ApplyOverridesToWorkflow();
                _tableRepairWorkflow.ResumeWithConfig(_config);

                if (_tableRepairWorkflow.IsPaused)
                {
                    ShowWorkflowError("恢复失败：流程仍处于暂停状态，请点「停机」后重新开始。");
                    return;
                }

                SessionState = SelfGrindSessionState.Running;
                StartPauseButtonText = "暂停";
                StartPauseIconKind = "Pause";
                return;
            }

            if (SessionState != SelfGrindSessionState.Idle)
            {
                ShowWorkflowError($"当前状态为 {SessionState}，无法执行此操作。");
                return;
            }

            Logs.LogInfo("[SelfGrind-Debug] ToggleRun: start new workflow from Idle");

            if (_tableRepairWorkflow.IsActive)
            {
                ShowWorkflowError("后台流程仍在运行，请先点「停机」后再开始。");
                return;
            }

            _workflowCts?.Cancel();
            _workflowCts = new CancellationTokenSource();
            ResetOverviewProgress();
            _pendingNextStep = TableRepairWorkflowStep.Rapid;
            ApplyOverridesToWorkflow();

            var request = new TableRepairRequest
            {
                A = _calibrationA,
                B = _calibrationB,
                GrindAmount = _grindAmount,
                Config = CloneConfig(_config),
                RunMode = TableRepairRunMode.Debug,
                PhaseWeights = new SelfGrindPhaseWeights()
            };

            SessionState = SelfGrindSessionState.Running;
            StartPauseButtonText = "暂停";
            StartPauseIconKind = "Pause";

            var cancellationToken = _workflowCts.Token;
            _ = RunWorkflowInBackgroundAsync(request, cancellationToken);
        }

        private async Task RunWorkflowInBackgroundAsync(
            TableRepairRequest request,
            CancellationToken cancellationToken)
        {
            try
            {
                Logs.LogInfo("[SelfGrind-Debug] RunWorkflowInBackgroundAsync started");
                var outcome = await _tableRepairWorkflow
                    .RunAsync(request, this, cancellationToken)
                    .ConfigureAwait(false);

                RxApp.MainThreadScheduler.Schedule(() => HandleWorkflowOutcome(outcome));
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("[SelfGrind-Debug] RunWorkflowInBackgroundAsync cancelled");
                RxApp.MainThreadScheduler.Schedule(() =>
                {
                    if (SessionState != SelfGrindSessionState.Completed)
                    {
                        SessionState = SelfGrindSessionState.Idle;
                        StartPauseButtonText = "开始";
                        StartPauseIconKind = "Play";
                    }
                });
            }
            catch (Exception ex)
            {
                var msg = $"调试启动异常: {ex.Message}";
                Logs.LogError($"Self-Grind debug start failed: {ex.Message}");
                RxApp.MainThreadScheduler.Schedule(() =>
                {
                    ShowWorkflowError(msg);
                    SessionState = SelfGrindSessionState.Failed;
                    StartPauseButtonText = "开始";
                    StartPauseIconKind = "Play";
                });
            }
            finally
            {
                RxApp.MainThreadScheduler.Schedule(() => _workflowCts = null);
            }
        }

        private async Task FinishDebugWorkflowAsync()
        {
            try
            {
                ApplyOverridesToWorkflow();
                _tableRepairWorkflow.ResumeWithConfig(_config);
                if (_workflowCts != null)
                {
                    await Task.Delay(200);
                }
            }
            catch (Exception ex)
            {
                Logs.LogError($"Self-Grind debug finish failed: {ex.Message}");
            }
        }

        private async Task FastForwardAsync()
        {
            await _tableRepairWorkflow.RequestFastForwardAsync();
        }

        private async Task StopAsync()
        {
            await _tableRepairWorkflow.RequestDebugStopAsync();
            await WaitForWorkflowInactiveAsync();
            SessionState = SelfGrindSessionState.Idle;
            StartPauseButtonText = "开始";
            StartPauseIconKind = "Play";
            ResetOverviewProgress();
            ApplyStepPresentation(TableRepairWorkflowStep.Rapid, 0);
        }

        private async Task CloseAsync()
        {
            if (SessionState == SelfGrindSessionState.Running
                || SessionState == SelfGrindSessionState.Paused)
            {
                if (MessageBox.Show(
                        "流程尚未结束，确定关闭调试界面吗？",
                        Title,
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    return;
                }

                await _tableRepairWorkflow.RequestDebugStopAsync();
                await WaitForWorkflowInactiveAsync();
            }

            RequestClose?.Invoke(new DialogResult(ButtonResult.OK));
        }

        private void HandleWorkflowOutcome(TableRepairOutcome outcome)
        {
            switch (outcome)
            {
                case TableRepairOutcome.Success:
                    SessionState = SelfGrindSessionState.Completed;
                    StartPauseButtonText = "开始";
                    StartPauseIconKind = "Play";
                    Logs.LogInfo("[SelfGrind-Debug] Workflow completed successfully");
                    break;
                case TableRepairOutcome.Cancelled:
                    SessionState = SelfGrindSessionState.Idle;
                    StartPauseButtonText = "开始";
                    StartPauseIconKind = "Play";
                    Logs.LogInfo("[SelfGrind-Debug] Workflow cancelled");
                    break;
                case TableRepairOutcome.Failed:
                    SessionState = SelfGrindSessionState.Failed;
                    StartPauseButtonText = "开始";
                    StartPauseIconKind = "Play";
                    if (string.IsNullOrWhiteSpace(_lastWorkflowError))
                    {
                        ShowWorkflowError("流程失败，请查看日志或重新点「开始」重试。");
                    }

                    Logs.LogInfo("[SelfGrind-Debug] Workflow failed");
                    break;
            }
        }

        private async Task WaitForWorkflowInactiveAsync()
        {
            var timeout = DateTime.UtcNow.AddSeconds(120);
            while (_tableRepairWorkflow.IsActive && DateTime.UtcNow < timeout)
            {
                await Task.Delay(100);
            }
        }

        private void ApplyOverridesToWorkflow()
        {
            TableRepairWorkflowStep step;
            if (_pendingNextStep.HasValue && SessionState == SelfGrindSessionState.Paused)
            {
                step = _pendingNextStep.Value;
            }
            else
            {
                step = MapPhaseToStep(CurrentStep) ?? TableRepairWorkflowStep.Rapid;
            }

            if (step == TableRepairWorkflowStep.SparkOut)
            {
                if (TryParseValue(DebugTargetTime, out var seconds) && seconds > 0)
                {
                    _sparkOutTotalSeconds = seconds;
                    _tableRepairWorkflow.SetDebugPhaseOverrides(0, 0, seconds, true);
                }
                else
                {
                    _sparkOutTotalSeconds = _config.SparkOutSeconds > 0 ? _config.SparkOutSeconds : 20;
                    _tableRepairWorkflow.SetDebugPhaseOverrides(0, 0, 0, false);
                }

                return;
            }

            if (TryParseValue(DebugTargetPosition, out var position)
                && TryParseValue(DebugTargetSpeed, out var speed)
                && position > 0
                && speed > 0)
            {
                _phaseTargetUm = position;
                _phaseSpeedUmS = speed;
                _tableRepairWorkflow.SetDebugPhaseOverrides(position, speed, 0, true);
                TargetPosition = $"{position:F3} um";
            }
            else
            {
                _tableRepairWorkflow.SetDebugPhaseOverrides(0, 0, 0, false);
            }
        }

        private void ShowWorkflowError(string message)
        {
            ReportWorkflowError(message);
        }

        private void UpdateDebugTargetLinkage()
        {
            if (_isUpdatingLinkage)
            {
                return;
            }

            _isUpdatingLinkage = true;
            try
            {
                var hasPos = TryParseValue(DebugTargetPosition, out var position);
                var hasSpeed = TryParseValue(DebugTargetSpeed, out var speed);
                var hasTime = TryParseValue(DebugTargetTime, out var time);

                if (hasPos && hasSpeed && hasTime && position > 0 && speed > 0)
                {
                    DebugTargetTime = ToFieldText(position / speed);
                    return;
                }

                if (hasPos && hasSpeed && position > 0 && speed > 0)
                {
                    DebugTargetTime = ToFieldText(position / speed);
                    return;
                }

                if (hasSpeed && hasTime && speed > 0 && time > 0)
                {
                    DebugTargetPosition = ToFieldText(speed * time);
                    return;
                }

                if (hasPos && hasTime && time > 0)
                {
                    DebugTargetSpeed = ToFieldText(position / time);
                }
            }
            finally
            {
                _isUpdatingLinkage = false;
            }
        }

        private void ClearDebugTargetInputs()
        {
            _isUpdatingLinkage = true;
            try
            {
                DebugTargetPosition = "0";
                DebugTargetSpeed = "0";
                DebugTargetTime = "0";
            }
            finally
            {
                _isUpdatingLinkage = false;
            }
        }

        private void ResetOverviewProgress()
        {
            RapidOverviewProgress = 0;
            SafetyOverviewProgress = 0;
            GrindOverviewProgress = 0;
            SparkOutOverviewProgress = 0;
            EscapeOverviewProgress = 0;
        }

        private void MarkOverviewComplete(TableRepairWorkflowStep step)
        {
            switch (step)
            {
                case TableRepairWorkflowStep.Rapid:
                    RapidOverviewProgress = 100;
                    break;
                case TableRepairWorkflowStep.Safety:
                    SafetyOverviewProgress = 100;
                    break;
                case TableRepairWorkflowStep.Grind:
                    GrindOverviewProgress = 100;
                    break;
                case TableRepairWorkflowStep.SparkOut:
                    SparkOutOverviewProgress = 100;
                    break;
                case TableRepairWorkflowStep.Escape:
                    EscapeOverviewProgress = 100;
                    break;
            }
        }

        private void ApplyStepPresentation(TableRepairWorkflowStep step, double progress)
        {
            CurrentStep = StepLabel(step);
            CurrentStepDescription = StepDescription(step);
            CurrentStepBrush = StepBrush(step);
            CurrentStepProgress = progress;
            CurrentStepPercent = $"{progress:F0}%";
        }

        private void UpdateLiveDisplay(double wheelPositionUm, double wheelRpm)
        {
            CurrentPosition = $"{wheelPositionUm:F3} um";
            SpindleSpeed = $"{wheelRpm:F0} rpm";
        }

        private void UpdateRemainingTime(double wheelPositionUm)
        {
            if (SessionState != SelfGrindSessionState.Running)
            {
                return;
            }

            var step = MapPhaseToStep(CurrentStep);
            if (step == TableRepairWorkflowStep.SparkOut)
            {
                var remaining = Math.Max(0, _sparkOutTotalSeconds - _sparkOutElapsedSeconds);
                RemainingTime = FormatDuration(remaining);
                return;
            }

            var speed = _phaseSpeedUmS > 0 ? _phaseSpeedUmS : ResolveDefaultSpeed(step);
            if (speed <= 0)
            {
                RemainingTime = "--:--:--";
                return;
            }

            var distance = Math.Abs(_phaseTargetUm - wheelPositionUm);
            RemainingTime = FormatDuration(distance / speed);
        }

        private double ResolveDefaultSpeed(TableRepairWorkflowStep? step)
        {
            if (_config == null || !step.HasValue)
            {
                return 0;
            }

            switch (step.Value)
            {
                case TableRepairWorkflowStep.Rapid:
                    return _config.RapidMoveSpeed > 0 ? _config.RapidMoveSpeed : 10000;
                case TableRepairWorkflowStep.Safety:
                    return _config.SafetyGapSpeed > 0 ? _config.SafetyGapSpeed : 10;
                case TableRepairWorkflowStep.Grind:
                    return _config.GrindSpeed > 0 ? _config.GrindSpeed : 1;
                case TableRepairWorkflowStep.Escape:
                    return _config.EscapeSpeed > 0 ? _config.EscapeSpeed : 1;
                default:
                    return 0;
            }
        }

        private void UpdateFooterStatus()
        {
            FooterStatus = $"调试模式 | {SessionState} | WF:{(_tableRepairWorkflow.IsActive ? "运行" : "空闲")} | {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
        }

        private double GetWheelPosition()
        {
            if (!_controlCard.Initialized)
            {
                return 0;
            }

            return _controlCard.GetActualPosition((ushort)AxisType.Wheel);
        }

        private static TableRepairWorkflowStep? MapPhaseToStep(string phase)
        {
            if (string.IsNullOrWhiteSpace(phase))
            {
                return null;
            }

            switch (phase.Trim())
            {
                case "快进":
                case "rapid":
                    return TableRepairWorkflowStep.Rapid;
                case "安全":
                case "safety":
                    return TableRepairWorkflowStep.Safety;
                case "切削":
                case "grind":
                    return TableRepairWorkflowStep.Grind;
                case "Spark Out":
                case "sparkout":
                    return TableRepairWorkflowStep.SparkOut;
                case "Escape":
                case "escape":
                    return TableRepairWorkflowStep.Escape;
                default:
                    return null;
            }
        }

        private static string StepLabel(TableRepairWorkflowStep step)
        {
            switch (step)
            {
                case TableRepairWorkflowStep.Rapid:
                    return "rapid";
                case TableRepairWorkflowStep.Safety:
                    return "safety";
                case TableRepairWorkflowStep.Grind:
                    return "grind";
                case TableRepairWorkflowStep.SparkOut:
                    return "sparkout";
                case TableRepairWorkflowStep.Escape:
                    return "escape";
                default:
                    return step.ToString().ToLowerInvariant();
            }
        }

        private static string StepDescription(TableRepairWorkflowStep step)
        {
            switch (step)
            {
                case TableRepairWorkflowStep.Rapid:
                    return "快速定位到研磨起始位置";
                case TableRepairWorkflowStep.Safety:
                    return "安全慢速接近 D 点（B − 缓冲）";
                case TableRepairWorkflowStep.Grind:
                    return "按研磨量进行切削";
                case TableRepairWorkflowStep.SparkOut:
                    return "Spark Out 空转";
                case TableRepairWorkflowStep.Escape:
                    return "Escape 退刀";
                default:
                    return string.Empty;
            }
        }

        private static Brush StepBrush(TableRepairWorkflowStep step)
        {
            switch (step)
            {
                case TableRepairWorkflowStep.Rapid:
                    return CreateBrush("#2E8BFF");
                case TableRepairWorkflowStep.Safety:
                    return CreateBrush("#B066FF");
                case TableRepairWorkflowStep.Grind:
                    return CreateBrush("#FF4545");
                case TableRepairWorkflowStep.SparkOut:
                    return CreateBrush("#FFB020");
                case TableRepairWorkflowStep.Escape:
                    return CreateBrush("#2FCB63");
                default:
                    return CreateBrush("#D8DEE6");
            }
        }

        private static SolidColorBrush CreateBrush(string hex)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }

        private static string FormatDuration(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds))
            {
                return "--:--:--";
            }

            var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return span.TotalHours >= 1
                ? span.ToString(@"hh\:mm\:ss")
                : span.ToString(@"mm\:ss");
        }

        private static bool TryParseValue(string text, out double value)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
        }

        private static string ToFieldText(double value)
        {
            return value.ToString("0.########", CultureInfo.InvariantCulture);
        }

        private static SelfGrindConfig CloneConfig(SelfGrindConfig source)
        {
            if (source == null)
            {
                return new SelfGrindConfig();
            }

            return new SelfGrindConfig
            {
                WheelRpm = source.WheelRpm,
                TableRpm = source.TableRpm,
                EscapeSpeed = source.EscapeSpeed,
                EscapeDistance = source.EscapeDistance,
                WheelOverloadRate = source.WheelOverloadRate,
                TableOverloadRate = source.TableOverloadRate,
                WheelOverloadLimit = source.WheelOverloadLimit,
                TableOverloadLimit = source.TableOverloadLimit,
                OverloadStabilizeSeconds = source.OverloadStabilizeSeconds,
                GrindSpeed = source.GrindSpeed,
                GrindWaitSeconds = source.GrindWaitSeconds,
                SparkOutSeconds = source.SparkOutSeconds,
                RapidMoveSpeed = source.RapidMoveSpeed,
                SafetyGapSpeed = source.SafetyGapSpeed,
                SafetyEndBuffer = source.SafetyEndBuffer,
                RapidApproachOffset = source.RapidApproachOffset,
                A = source.A,
                B = source.B,
                ReplaceAllThreeTables = source.ReplaceAllThreeTables
            };
        }
    }
}