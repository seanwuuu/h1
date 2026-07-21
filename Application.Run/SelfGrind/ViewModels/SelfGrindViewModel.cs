using Application.Run.SelfGrind.Models;
using Application.Run.SelfGrind.Services;
using Core.Models;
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

namespace Application.Run.SelfGrind.ViewModels
{
    public class SelfGrindViewModel : ReactiveObject, ITableRepairWorkflowProgress, IDialogAware
    {
        private readonly ISelfGrindConfigService _configService;
        private readonly ISelfGrindMessagesService _messagesService;
        private readonly ISelfGrindLimitsService _limitsService;
        private readonly ITableRepairWorkflow _tableRepairWorkflow;
        private readonly IInventerService _inventerService;
        private readonly IControlCard _controlCard;
        private readonly IDialogService _dialogService;
        private CancellationTokenSource _workflowCts;
        private SelfGrindLimits _limits = new SelfGrindLimits();
        private string _grindAmountExceedsConfirmMessage = string.Empty;
        private string _runConditionUnsafeMessage = string.Empty;
        private string _closeConfirmWhileRunning = string.Empty;
        private string _closeConfirmWhilePaused = string.Empty;
        private bool _isUpdatingLinkage;
        private bool _metricsFrozen;
        private bool _closeInProgress;
        private bool _allowCloseBypass;
        private IDisposable _liveTelemetrySubscription;
        private SelfGrindConfig _motionConfigFields = new SelfGrindConfig();
        private double? _lastTelemetryJumpSampleUm;
        private DateTime _lastTelemetryJumpLogUtc = DateTime.MinValue;

        [Reactive] public string A { get; set; } = "0.000";
        [Reactive] public string B { get; set; } = "0.000";
        [Reactive] public bool ReplaceAllThreeTables { get; set; } = true;
        [Reactive] public string GrindAmount { get; set; } = "0.000";
        [Reactive] public double RecommendedGrindAmount { get; set; }
        [Reactive] public string RecommendedGrindAmountText { get; set; } = string.Empty;
        [Reactive] public string ValidationMessage { get; set; }
        [Reactive] public string ValidationMessageInParens { get; set; }
        [Reactive] public bool HasRunConditionUnsafe { get; set; }
        [Reactive] public SelfGrindSessionState SessionState { get; set; } = SelfGrindSessionState.Idle;

        public bool CanEditCalibration => SessionState != SelfGrindSessionState.Paused;

        [Reactive] public string WheelRpm { get; set; } = "0";
        [Reactive] public string TableRpm { get; set; } = "0";
        [Reactive] public string EscapeSpeed { get; set; } = "0";
        [Reactive] public string EscapeDistance { get; set; } = "0";
        [Reactive] public string WheelOverloadRate { get; set; } = "0";
        [Reactive] public string TableOverloadRate { get; set; } = "0";
        [Reactive] public string WheelOverloadLimit { get; set; } = "0";
        [Reactive] public string TableOverloadLimit { get; set; } = "0";
        [Reactive] public string OverloadStabilizeSeconds { get; set; } = "0";
        [Reactive] public string GrindSpeed { get; set; } = "0";
        [Reactive] public string GrindWaitSeconds { get; set; } = "0";
        [Reactive] public string SparkOutSeconds { get; set; } = "0";

        [Reactive] public string WheelRpmMaxHint { get; set; }
        [Reactive] public string TableRpmMaxHint { get; set; }
        [Reactive] public string EscapeSpeedMaxHint { get; set; }
        [Reactive] public string WheelOverloadRateMaxHint { get; set; }
        [Reactive] public string TableOverloadRateMaxHint { get; set; }
        [Reactive] public string WheelOverloadLimitMaxHint { get; set; }
        [Reactive] public string TableOverloadLimitMaxHint { get; set; }
        [Reactive] public string GrindSpeedMaxHint { get; set; }

        [Reactive] public string CurrentDate { get; set; }
        [Reactive] public double WheelRpmActual { get; set; }
        [Reactive] public double TableRpmActual { get; set; }
        [Reactive] public double WheelOverloadPercent { get; set; }
        [Reactive] public double TableOverloadPercent { get; set; }
        [Reactive] public bool WheelOverloadAlertActive { get; set; }
        [Reactive] public bool TableOverloadAlertActive { get; set; }
        [Reactive] public string WheelPositionUm { get; set; } = "0.000";
        [Reactive] public string StartPositionUm { get; set; } = "0.000";
        [Reactive] public string EndPositionUm { get; set; } = "0.000";
        [Reactive] public double TimeProgress { get; set; }
        [Reactive] public double ProcessProgress { get; set; }
        [Reactive] public string ProcessCompleteText { get; set; } = "Complete!";
        [Reactive] public string CurrentPhaseText { get; set; } = "Idle";
        [Reactive] public string CurrentPhaseTextInParens { get; set; } = "（Idle）";

        public ICommand SaveConfigCommand { get; }
        public ICommand StartCommand { get; }
        public ICommand PauseCommand { get; }
        public ICommand StopCommand { get; }
        public ICommand CloseCommand { get; }
        public ICommand OpenDebugCommand { get; }
        public string Title { get; set; } = "一键修台";

        public event Action<IDialogResult> RequestClose;

        public SelfGrindViewModel(
            ISelfGrindConfigService configService,
            ISelfGrindMessagesService messagesService,
            ISelfGrindLimitsService limitsService,
            ITableRepairWorkflow tableRepairWorkflow,
            IInventerService inventerService,
            IControlCard controlCard,
            IDialogService dialogService)
        {
            _configService = configService;
            _messagesService = messagesService;
            _limitsService = limitsService;
            _tableRepairWorkflow = tableRepairWorkflow;
            _inventerService = inventerService;
            _controlCard = controlCard;
            _dialogService = dialogService;
            _inventerService.TorqueAccidentThreshold = 50.0;
            CurrentDate = DateTime.Now.ToString("yyyy/MM/dd");

            var canSave = this.WhenAnyValue(x => x.SessionState)
                .Select(state => state != SelfGrindSessionState.Running
                    && state != SelfGrindSessionState.Paused);
            SaveConfigCommand = ReactiveCommand.CreateFromTask(SaveConfigAsync, canSave);

            CloseCommand = ReactiveCommand.CreateFromTask(CloseAsync);

            OpenDebugCommand = ReactiveCommand.Create(OpenDebugView);
            var canStart = this.WhenAnyValue(
                x => x.A,
                x => x.B,
                x => x.GrindAmount,
                x => x.SessionState,
                x => x.HasRunConditionUnsafe,
                (a, b, grindAmount, sessionState, unsafeValues) =>
                    CanStart(sessionState, unsafeValues, a, b, grindAmount));

            StartCommand = ReactiveCommand.CreateFromTask(StartGrindAsync, canStart);

            PauseCommand = ReactiveCommand.CreateFromTask(
                PauseGrindAsync,
                this.WhenAnyValue(x => x.SessionState)
                    .Select(state => state == SelfGrindSessionState.Running));

            StopCommand = ReactiveCommand.CreateFromTask(
                StopGrindAsync,
                this.WhenAnyValue(x => x.SessionState)
                    .Select(state => state == SelfGrindSessionState.Running
                        || state == SelfGrindSessionState.Paused));

            this.WhenAnyValue(x => x.SessionState)
                .Subscribe(_ => this.RaisePropertyChanged(nameof(CanEditCalibration)));

            this.WhenAnyValue(x => x.A, x => x.B, x => x.ReplaceAllThreeTables)
                .Subscribe(_ =>
                {
                    UpdateRecommendedGrindAmount(autoFillGrindAmount: true);
                    UpdateGrindWaitFromSpeedAndAmount();
                    RefreshLimitsValidation();
                });

            this.WhenAnyValue(x => x.GrindAmount)
                .Subscribe(_ =>
                {
                    UpdateRecommendedGrindAmount(autoFillGrindAmount: false);
                    UpdateGrindWaitFromSpeedAndAmount();
                    RefreshLimitsValidation();
                });

            this.WhenAnyValue(x => x.GrindSpeed)
                .Subscribe(_ =>
                {
                    if (_isUpdatingLinkage)
                    {
                        return;
                    }

                    UpdateGrindWaitFromSpeedAndAmount();
                    RefreshLimitsValidation();
                });

            this.WhenAnyValue(x => x.GrindWaitSeconds)
                .Subscribe(_ =>
                {
                    if (_isUpdatingLinkage)
                    {
                        return;
                    }

                    UpdateGrindSpeedFromWaitAndAmount();
                    RefreshLimitsValidation();
                });

            this.WhenAnyValue(
                    x => x.WheelRpm,
                    x => x.TableRpm,
                    x => x.EscapeSpeed,
                    x => x.WheelOverloadRate,
                    x => x.TableOverloadRate,
                    x => x.WheelOverloadLimit,
                    x => x.TableOverloadLimit)
                .Subscribe(_ => RefreshLimitsValidation());
        }

        public bool CanCloseDialog()
        {
            Logs.LogInfo(
                $"[SelfGrind] CanCloseDialog: SessionState={SessionState} closeInProgress={_closeInProgress} allowBypass={_allowCloseBypass}");

            if (_allowCloseBypass)
            {
                StopLiveTelemetry();
                return true;
            }

            if (SessionState != SelfGrindSessionState.Running
                && SessionState != SelfGrindSessionState.Paused)
            {
                StopLiveTelemetry();
                return true;
            }

            if (_closeInProgress)
            {
                return false;
            }

            Logs.LogInfo("[SelfGrind] CanCloseDialog: deferring to CloseAsync (async path)");
            _ = CloseAsync();
            return false;
        }

        public void OnDialogClosed()
        {
            _allowCloseBypass = false;
            _closeInProgress = false;
            StopLiveTelemetry();
        }

        public void OnDialogOpened(IDialogParameters parameters)
        {
            StartLiveTelemetry();

            _ = InitializeAsync().ContinueWith(
                task =>
                {
                    if (task.IsFaulted && task.Exception != null)
                    {
                        var message = task.Exception.GetBaseException().Message;
                        ShowWorkflowError($"加载配置失败：{message}");
                        Logs.LogError($"[SelfGrind] InitializeAsync failed: {task.Exception}");
                    }
                },
                TaskScheduler.FromCurrentSynchronizationContext());
        }

        public void ReportPhase(string phase)
        {
            RxApp.MainThreadScheduler.Schedule(() => SetCurrentPhase(phase));
        }

        public void ReportTelemetry(
            double wheelPositionUm,
            double wheelRpm,
            double tableRpm,
            double wheelOverloadPercent,
            double tableOverloadPercent)
        {
            if (SessionState == SelfGrindSessionState.Paused)
            {
                return;
            }

            RxApp.MainThreadScheduler.Schedule(() =>
            {
                LogTelemetryJumpIfNeeded("WorkflowTelemetry", wheelPositionUm);
                WheelPositionUm = wheelPositionUm.ToString("F3");
                WheelRpmActual = wheelRpm;
                TableRpmActual = tableRpm;
                WheelOverloadPercent = wheelOverloadPercent;
                TableOverloadPercent = tableOverloadPercent;
            });
        }

        public void ReportProgress(double timeProgress, double processProgress)
        {
            if (_metricsFrozen)
            {
                return;
            }

            RxApp.MainThreadScheduler.Schedule(() =>
            {
                TimeProgress = timeProgress;
                ProcessProgress = processProgress;
            });
        }

        public void ReportStartPosition(double startPositionUm)
        {
            if (_metricsFrozen)
            {
                return;
            }

            RxApp.MainThreadScheduler.Schedule(() =>
                StartPositionUm = startPositionUm.ToString("F3"));
        }

        public void ReportEndPosition(double endPositionUm)
        {
            if (_metricsFrozen)
            {
                return;
            }

            RxApp.MainThreadScheduler.Schedule(() =>
                EndPositionUm = endPositionUm.ToString("F3"));
        }

        public void ReportWorkflowError(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            ShowWorkflowError(message);
        }

        public void ReportOverloadAlert(bool wheelExceeded, bool tableExceeded)
        {
            Logs.LogInfo(
                $"[SelfGrind] overload UI alert wheel={wheelExceeded} table={tableExceeded}");
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                WheelOverloadAlertActive = wheelExceeded;
                TableOverloadAlertActive = tableExceeded;
            });
        }

        public void ClearOverloadAlert()
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                WheelOverloadAlertActive = false;
                TableOverloadAlertActive = false;
            });
        }

        private void ShowWorkflowError(string message)
        {
            Logs.LogError($"[SelfGrind] {message}");
            RxApp.MainThreadScheduler.Schedule(() =>
                MessageBox.Show(
                    message,
                    Title,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning));
        }

        private async Task InitializeAsync()
        {
            var messages = await _messagesService.LoadAsync().ConfigureAwait(false);
            var limits = await _limitsService.LoadAsync().ConfigureAwait(false);
            var config = await _configService.LoadAsync().ConfigureAwait(false);

            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _grindAmountExceedsConfirmMessage = messages?.GrindAmountExceedsConfirm
                    ?? new SelfGrindMessages().GrindAmountExceedsConfirm;
                _runConditionUnsafeMessage = messages?.RunConditionUnsafe
                    ?? new SelfGrindMessages().RunConditionUnsafe;
                _closeConfirmWhileRunning = messages?.CloseConfirmWhileRunning
                    ?? new SelfGrindMessages().CloseConfirmWhileRunning;
                _closeConfirmWhilePaused = messages?.CloseConfirmWhilePaused
                    ?? new SelfGrindMessages().CloseConfirmWhilePaused;
                ProcessCompleteText = string.IsNullOrWhiteSpace(messages?.ProcessCompleteText)
                    ? new SelfGrindMessages().ProcessCompleteText
                    : messages.ProcessCompleteText;

                _limits = limits ?? new SelfGrindLimits();
                ApplyConfig(config);
                UpdateRecommendedGrindAmount(autoFillGrindAmount: true);
                UpdateGrindWaitFromSpeedAndAmount();
                RefreshLimitsValidation();
                Logs.LogInfo(
                    $"[SelfGrind] UI initialized WheelRpm={WheelRpm} TableRpm={TableRpm} GrindSpeed={GrindSpeed} SparkOut={SparkOutSeconds}");
            });
        }

        private void ApplyConfig(SelfGrindConfig config)
        {
            if (config == null)
            {
                return;
            }

            WheelRpm = ToFieldText(config.WheelRpm);
            TableRpm = ToFieldText(config.TableRpm > 0 ? config.TableRpm : 200);
            EscapeSpeed = ToFieldText(config.EscapeSpeed);
            EscapeDistance = ToFieldText(config.EscapeDistance);
            WheelOverloadRate = ToFieldText(config.WheelOverloadRate);
            TableOverloadRate = ToFieldText(config.TableOverloadRate);
            WheelOverloadLimit = ToFieldText(config.WheelOverloadLimit);
            TableOverloadLimit = ToFieldText(config.TableOverloadLimit);
            OverloadStabilizeSeconds = ToFieldText(config.OverloadStabilizeSeconds);
            GrindSpeed = ToFieldText(config.GrindSpeed);
            GrindWaitSeconds = ToFieldText(config.GrindWaitSeconds);
            SparkOutSeconds = ToFieldText(config.SparkOutSeconds);
            _motionConfigFields = new SelfGrindConfig
            {
                RapidMoveSpeed = config.RapidMoveSpeed > 0 ? config.RapidMoveSpeed : 10000,
                SafetyGapSpeed = config.SafetyGapSpeed > 0 ? config.SafetyGapSpeed : 10,
                SafetyEndBuffer = config.SafetyEndBuffer > 0 ? config.SafetyEndBuffer : 20,
                RapidApproachOffset = config.RapidApproachOffset > 0 ? config.RapidApproachOffset : 1000
            };
            A = ToFieldText(config.A);
            B = ToFieldText(config.B);
            ReplaceAllThreeTables = config.ReplaceAllThreeTables;
        }

        private SelfGrindConfig BuildConfig()
        {
            return new SelfGrindConfig
            {
                WheelRpm = ParseFieldOrZero(WheelRpm),
                TableRpm = ParseFieldOrZero(TableRpm),
                EscapeSpeed = ParseFieldOrZero(EscapeSpeed),
                EscapeDistance = ParseFieldOrZero(EscapeDistance),
                WheelOverloadRate = ParseFieldOrZero(WheelOverloadRate),
                TableOverloadRate = ParseFieldOrZero(TableOverloadRate),
                WheelOverloadLimit = ParseFieldOrZero(WheelOverloadLimit),
                TableOverloadLimit = ParseFieldOrZero(TableOverloadLimit),
                OverloadStabilizeSeconds = ParseFieldOrZero(OverloadStabilizeSeconds),
                GrindSpeed = ParseFieldOrZero(GrindSpeed),
                GrindWaitSeconds = ParseFieldOrZero(GrindWaitSeconds),
                SparkOutSeconds = ParseFieldOrZero(SparkOutSeconds),
                RapidMoveSpeed = _motionConfigFields.RapidMoveSpeed,
                SafetyGapSpeed = _motionConfigFields.SafetyGapSpeed,
                SafetyEndBuffer = _motionConfigFields.SafetyEndBuffer,
                RapidApproachOffset = _motionConfigFields.RapidApproachOffset,
                A = ParseFieldOrZero(A),
                B = ParseFieldOrZero(B),
                ReplaceAllThreeTables = ReplaceAllThreeTables
            };
        }

        private async Task SaveConfigAsync()
        {
            await _configService.SaveAsync(BuildConfig());
            Logs.LogInfo("Self-Grind config saved.");
        }

        private Task StartGrindAsync()
        {
            if (SessionState == SelfGrindSessionState.Paused)
            {
                Logs.LogInfo("[SelfGrind] Resume requested");

                if (HasRunConditionUnsafe)
                {
                    ShowWorkflowError("运行条件不安全，无法恢复。");
                    return Task.CompletedTask;
                }

                if (!_tableRepairWorkflow.IsActive)
                {
                    ShowWorkflowError("后台流程已结束，请点「停止」后重新开始。");
                    SetSessionState(SelfGrindSessionState.Idle);
                    SetCurrentPhase("Idle");
                    return Task.CompletedTask;
                }

                _tableRepairWorkflow.ResumeWithConfig(BuildConfig());

                if (_tableRepairWorkflow.IsPaused)
                {
                    ShowWorkflowError("恢复失败：流程仍处于暂停状态。");
                    return Task.CompletedTask;
                }

                SetSessionState(SelfGrindSessionState.Running);
                StopLiveTelemetry();
                return Task.CompletedTask;
            }

            if (SessionState == SelfGrindSessionState.Running)
            {
                return Task.CompletedTask;
            }

            if (!TryParseValue(A, out var a) || !TryParseValue(B, out var b) || !TryParseValue(GrindAmount, out var grindAmount))
            {
                ShowWorkflowError("请先填写有效的 A/B/研磨量。");
                return Task.CompletedTask;
            }

            if (grindAmount > RecommendedGrindAmount
                && RecommendedGrindAmount > 0
                && MessageBox.Show(
                    _grindAmountExceedsConfirmMessage,
                    "一键修台",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return Task.CompletedTask;
            }

            if (_tableRepairWorkflow.IsActive)
            {
                ShowWorkflowError("后台流程仍在运行，请先点「停止」后再开始。");
                return Task.CompletedTask;
            }

            StopLiveTelemetry();
            _metricsFrozen = false;
            _lastTelemetryJumpSampleUm = null;
            _lastTelemetryJumpLogUtc = DateTime.MinValue;
            _workflowCts?.Cancel();
            _workflowCts = new CancellationTokenSource();
            TimeProgress = 0;
            ProcessProgress = 0;
            StartPositionUm = "0.000";
            EndPositionUm = "0.000";
            SetSessionState(SelfGrindSessionState.Running);
            SetCurrentPhase("准备");

            var request = new TableRepairRequest
            {
                A = a,
                B = b,
                GrindAmount = grindAmount,
                Config = BuildConfig(),
                PhaseWeights = _limits.PhaseWeights ?? new SelfGrindPhaseWeights()
            };

            var cancellationToken = _workflowCts.Token;
            _ = RunWorkflowInBackgroundAsync(request, cancellationToken);
            return Task.CompletedTask;
        }

        private async Task RunWorkflowInBackgroundAsync(
            TableRepairRequest request,
            CancellationToken cancellationToken)
        {
            try
            {
                Logs.LogInfo("[SelfGrind] RunWorkflowInBackgroundAsync started");
                var outcome = await _tableRepairWorkflow
                    .RunAsync(request, this, cancellationToken)
                    .ConfigureAwait(false);

                RxApp.MainThreadScheduler.Schedule(() => HandleWorkflowOutcome(outcome));
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("[SelfGrind] RunWorkflowInBackgroundAsync cancelled");
                RxApp.MainThreadScheduler.Schedule(() =>
                {
                    if (SessionState != SelfGrindSessionState.Completed)
                    {
                        SetCurrentPhase("Idle");
                        SetSessionState(SelfGrindSessionState.Idle);
                        FreezeMetricsAndStartLiveTelemetry();
                    }
                });
            }
            catch (Exception ex)
            {
                Logs.LogError($"Self-Grind start failed: {ex.Message}");
                RxApp.MainThreadScheduler.Schedule(() =>
                {
                    ShowWorkflowError($"启动失败：{ex.Message}");
                    SetCurrentPhase("失败");
                    SetSessionState(SelfGrindSessionState.Failed);
                    FreezeMetricsAndStartLiveTelemetry();
                });
            }
            finally
            {
                RxApp.MainThreadScheduler.Schedule(() => _workflowCts = null);
            }
        }

        private async Task PauseGrindAsync()
        {
            if (SessionState != SelfGrindSessionState.Running)
            {
                return;
            }

            await _tableRepairWorkflow.RequestPauseAsync();
            SetSessionState(SelfGrindSessionState.Paused);
            StartLiveTelemetry();
        }

        private async Task StopGrindAsync()
        {
            if (SessionState != SelfGrindSessionState.Running
                && SessionState != SelfGrindSessionState.Paused)
            {
                return;
            }

            await _tableRepairWorkflow.RequestStopAsync();
            Logs.LogInfo("Self-Grind stop requested by user.");
        }

        private void HandleWorkflowOutcome(TableRepairOutcome outcome)
        {
            switch (outcome)
            {
                case TableRepairOutcome.Success:
                    Logs.LogInfo("Self-Grind workflow completed successfully.");
                    SetSessionState(SelfGrindSessionState.Completed);
                    FreezeMetricsAndStartLiveTelemetry();
                    break;
                case TableRepairOutcome.Cancelled:
                    Logs.LogInfo("Self-Grind workflow stopped.");
                    SetCurrentPhase("Idle");
                    SetSessionState(SelfGrindSessionState.Idle);
                    FreezeMetricsAndStartLiveTelemetry();
                    break;
                case TableRepairOutcome.Failed:
                    Logs.LogError("Self-Grind workflow failed.");
                    SetSessionState(SelfGrindSessionState.Failed);
                    FreezeMetricsAndStartLiveTelemetry();
                    break;
            }
        }

        private void FreezeMetricsAndStartLiveTelemetry()
        {
            _metricsFrozen = true;
            StartLiveTelemetry();
        }

        private void StartLiveTelemetry()
        {
            StopLiveTelemetry();
            _liveTelemetrySubscription = Observable.Interval(TimeSpan.FromMilliseconds(200))
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(_ => UpdateLiveTelemetry());
        }

        private void StopLiveTelemetry()
        {
            _liveTelemetrySubscription?.Dispose();
            _liveTelemetrySubscription = null;
        }

        private void UpdateLiveTelemetry()
        {
            if (!_controlCard.Initialized)
            {
                return;
            }

            var wheelPositionUm = _controlCard.GetActualPosition((ushort)AxisType.Wheel);
            LogTelemetryJumpIfNeeded("LiveTelemetry", wheelPositionUm);
            WheelPositionUm = wheelPositionUm.ToString("F3");
            WheelRpmActual = InventerFrequencyToWheelRpm(_inventerService.CurrentFrequency);

            if (_controlCard.ServoDatas.Count > (int)AxisType.Table)
            {
                TableRpmActual = _controlCard.ServoDatas[(int)AxisType.Table].ActualVelocity;
                TableOverloadPercent = _controlCard.ServoDatas[(int)AxisType.Table].ActualTorque;
            }

            WheelOverloadPercent = _inventerService.OutputTorque;
        }

        private void LogTelemetryJumpIfNeeded(string source, double wheelPositionUm)
        {
            if (_lastTelemetryJumpSampleUm.HasValue)
            {
                var delta = wheelPositionUm - _lastTelemetryJumpSampleUm.Value;
                if (Math.Abs(delta) > 20
                    && (DateTime.UtcNow - _lastTelemetryJumpLogUtc).TotalMilliseconds >= 200)
                {
                    Logs.LogInfo(
                        $"[SelfGrind] Telemetry jump source={source} pos={wheelPositionUm:F3} delta={delta:F3} phase={CurrentPhaseText} sessionState={SessionState}");
                    _lastTelemetryJumpLogUtc = DateTime.UtcNow;
                }
            }

            _lastTelemetryJumpSampleUm = wheelPositionUm;
        }

        private async Task CloseAsync()
        {
            if (_closeInProgress)
            {
                return;
            }

            _closeInProgress = true;
            try
            {
                if (!await TryPrepareCloseAsync().ConfigureAwait(true))
                {
                    return;
                }

                _allowCloseBypass = true;
                StopLiveTelemetry();
                Logs.LogInfo("[SelfGrind] CloseAsync: RequestClose invoked");
                RequestClose?.Invoke(new DialogResult(ButtonResult.OK));
            }
            finally
            {
                _closeInProgress = false;
            }
        }

        private void OpenDebugView()
        {
            if (_tableRepairWorkflow.IsActive)
            {
                MessageBox.Show(
                    "一键修台流程正在运行，请先停止后再打开调试界面。",
                    Title,
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (!TryParseValue(A, out var a) || !TryParseValue(B, out var b) || !TryParseValue(GrindAmount, out var grindAmount))
            {
                MessageBox.Show(
                    "请先填写有效的 A/B/研磨量后再打开调试界面。",
                    Title,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            try
            {
                var parameters = new DialogParameters
                {
                    { "A", a },
                    { "B", b },
                    { "GrindAmount", grindAmount },
                    { "Config", BuildConfig() }
                };
                _dialogService.ShowDialog(Names.SelfGrindDebugView, parameters, _ => { });
            }
            catch (Exception ex)
            {
                Logs.LogError($"Open self-grind debug dialog failed: {ex.Message}");
                ShowDebugWindowFallback();
            }
        }

        private static double InventerFrequencyToWheelRpm(double frequencyHz)
        {
            return frequencyHz / 0.04;
        }

        private static void ShowDebugWindowFallback()
        {
            MessageBox.Show(
                "无法打开调试对话框，请确认 Prism 对话框已注册。",
                "一键修台",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        private async Task<bool> TryPrepareCloseAsync()
        {
            if (SessionState == SelfGrindSessionState.Running)
            {
                Logs.LogInfo("[SelfGrind] TryPrepareCloseAsync: Running, prompting user");
                if (MessageBox.Show(
                        _closeConfirmWhileRunning,
                        Title,
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    Logs.LogInfo("[SelfGrind] TryPrepareCloseAsync: user cancelled");
                    return false;
                }

                await StopWorkflowForCloseAsync().ConfigureAwait(false);
            }
            else if (SessionState == SelfGrindSessionState.Paused)
            {
                Logs.LogInfo("[SelfGrind] TryPrepareCloseAsync: Paused, prompting user");
                if (MessageBox.Show(
                        _closeConfirmWhilePaused,
                        Title,
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    Logs.LogInfo("[SelfGrind] TryPrepareCloseAsync: user cancelled");
                    return false;
                }

                await StopWorkflowForCloseAsync().ConfigureAwait(false);
            }

            return true;
        }

        private async Task StopWorkflowForCloseAsync()
        {
            Logs.LogInfo("[SelfGrind] StopWorkflowForCloseAsync: RequestStopAsync then cancel token");
            await _tableRepairWorkflow.RequestStopAsync().ConfigureAwait(false);
            _workflowCts?.Cancel();
            await WaitForWorkflowInactiveAsync().ConfigureAwait(false);
        }

        private async Task WaitForWorkflowInactiveAsync()
        {
            if (!_tableRepairWorkflow.IsActive)
            {
                Logs.LogInfo("[SelfGrind] WaitForWorkflowInactive: already inactive");
                return;
            }

            Logs.LogInfo("[SelfGrind] WaitForWorkflowInactive: waiting for IsActive=false");
            var started = DateTime.UtcNow;
            var timeout = started.AddSeconds(120);
            var lastHeartbeat = started;

            while (_tableRepairWorkflow.IsActive && DateTime.UtcNow < timeout)
            {
                await Task.Delay(100).ConfigureAwait(false);

                var now = DateTime.UtcNow;
                if ((now - lastHeartbeat).TotalSeconds >= 5)
                {
                    lastHeartbeat = now;
                    var elapsedMs = (int)(now - started).TotalMilliseconds;
                    Logs.LogInfo(
                        $"[SelfGrind] WaitForWorkflowInactive heartbeat: IsActive=true elapsed={elapsedMs}ms thread={Environment.CurrentManagedThreadId}");
                }
            }

            var totalMs = (int)(DateTime.UtcNow - started).TotalMilliseconds;
            if (_tableRepairWorkflow.IsActive)
            {
                Logs.LogWarning(
                    $"[SelfGrind] WaitForWorkflowInactive timeout after {totalMs}ms; IsActive still true");
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                    MessageBox.Show(
                        "流程未能完全停止，界面将关闭但机器可能仍在运动。",
                        Title,
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning));
            }
            else
            {
                Logs.LogInfo($"[SelfGrind] WaitForWorkflowInactive completed in {totalMs}ms");
            }
        }

        private void SetSessionState(SelfGrindSessionState state)
        {
            SessionState = state;
            this.RaisePropertyChanged(nameof(CanEditCalibration));
        }

        private void UpdateRecommendedGrindAmount(bool autoFillGrindAmount)
        {
            if (!TryParseValue(A, out var a) || !TryParseValue(B, out var b))
            {
                RecommendedGrindAmount = 0;
                RecommendedGrindAmountText = string.Empty;
                RefreshHeaderValidation();
                return;
            }

            var delta = ReplaceAllThreeTables ? 200d : 60d;
            RecommendedGrindAmount = Math.Max(0, (a - b) + delta);
            RecommendedGrindAmountText = $"（推荐 {RecommendedGrindAmount:F3} um）";

            if (autoFillGrindAmount)
            {
                GrindAmount = RecommendedGrindAmount.ToString("F3");
            }

            RefreshHeaderValidation();
        }

        private void UpdateGrindWaitFromSpeedAndAmount()
        {
            if (!TryParseValue(GrindAmount, out var amount)
                || !TryParseValue(GrindSpeed, out var speed)
                || speed <= 0)
            {
                return;
            }

            _isUpdatingLinkage = true;
            try
            {
                GrindWaitSeconds = ToFieldText(amount / speed);
            }
            finally
            {
                _isUpdatingLinkage = false;
            }
        }

        private void UpdateGrindSpeedFromWaitAndAmount()
        {
            if (!TryParseValue(GrindAmount, out var amount)
                || !TryParseValue(GrindWaitSeconds, out var waitSeconds)
                || waitSeconds <= 0)
            {
                return;
            }

            _isUpdatingLinkage = true;
            try
            {
                GrindSpeed = ToFieldText(amount / waitSeconds);
            }
            finally
            {
                _isUpdatingLinkage = false;
            }
        }

        private void RefreshLimitsValidation()
        {
            WheelRpmMaxHint = BuildMaxHint(WheelRpm, _limits.WheelRpmMax);
            TableRpmMaxHint = BuildMaxHint(TableRpm, _limits.TableRpmMax);
            EscapeSpeedMaxHint = BuildMaxHint(EscapeSpeed, _limits.EscapeSpeedMax);
            WheelOverloadRateMaxHint = BuildMaxHint(WheelOverloadRate, _limits.WheelOverloadRateMax);
            TableOverloadRateMaxHint = BuildMaxHint(TableOverloadRate, _limits.TableOverloadRateMax);
            WheelOverloadLimitMaxHint = BuildMaxHint(WheelOverloadLimit, _limits.WheelOverloadLimitMax);
            TableOverloadLimitMaxHint = BuildMaxHint(TableOverloadLimit, _limits.TableOverloadLimitMax);
            GrindSpeedMaxHint = BuildMaxHint(GrindSpeed, _limits.GrindSpeedMax);

            HasRunConditionUnsafe =
                ExceedsMax(WheelRpm, _limits.WheelRpmMax)
                || ExceedsMax(TableRpm, _limits.TableRpmMax)
                || ExceedsMax(EscapeSpeed, _limits.EscapeSpeedMax)
                || ExceedsMax(WheelOverloadRate, _limits.WheelOverloadRateMax)
                || ExceedsMax(TableOverloadRate, _limits.TableOverloadRateMax)
                || ExceedsMax(WheelOverloadLimit, _limits.WheelOverloadLimitMax)
                || ExceedsMax(TableOverloadLimit, _limits.TableOverloadLimitMax)
                || ExceedsMax(GrindSpeed, _limits.GrindSpeedMax);

            RefreshHeaderValidation();
        }

        private void RefreshHeaderValidation()
        {
            if (HasRunConditionUnsafe)
            {
                ApplyValidation(_runConditionUnsafeMessage);
                return;
            }

            ApplyValidation(string.Empty);
        }

        private static string BuildMaxHint(string text, double max)
        {
            if (!TryParseValue(text, out var value))
            {
                return string.Empty;
            }

            return value > max ? $"<={FormatLimit(max)}" : string.Empty;
        }

        private static bool ExceedsMax(string text, double max)
        {
            if (!TryParseValue(text, out var value))
            {
                return false;
            }

            return value > max;
        }

        private static string FormatLimit(double max)
        {
            return max % 1 == 0 ? max.ToString("0") : max.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string ToFieldText(double value)
        {
            return value.ToString("0.########", CultureInfo.InvariantCulture);
        }

        private static double ParseFieldOrZero(string text)
        {
            return TryParseValue(text, out var value) ? value : 0;
        }

        private void SetCurrentPhase(string phase)
        {
            CurrentPhaseText = phase ?? string.Empty;
            CurrentPhaseTextInParens = string.IsNullOrEmpty(CurrentPhaseText)
                ? string.Empty
                : $"（{CurrentPhaseText}）";
        }

        private void ApplyValidation(string message)
        {
            ValidationMessage = message ?? string.Empty;
            ValidationMessageInParens = string.IsNullOrEmpty(ValidationMessage)
                ? string.Empty
                : $"（{ValidationMessage}）";
        }

        private static bool CanStart(
            SelfGrindSessionState sessionState,
            bool unsafeValues,
            string a,
            string b,
            string grindAmountText)
        {
            if (unsafeValues)
            {
                return false;
            }

            if (sessionState == SelfGrindSessionState.Running)
            {
                return false;
            }

            if (sessionState == SelfGrindSessionState.Paused)
            {
                return true;
            }

            if (sessionState != SelfGrindSessionState.Idle
                && sessionState != SelfGrindSessionState.Completed
                && sessionState != SelfGrindSessionState.Failed)
            {
                return false;
            }

            return CanStartGrindAmount(a, b, grindAmountText);
        }

        private static bool CanStartGrindAmount(string a, string b, string grindAmountText)
        {
            if (!TryParseValue(a, out _) || !TryParseValue(b, out _))
            {
                return false;
            }
            //使用 out _ 表示丢弃转换后的值，只关心转换是否成功
            return TryParseValue(grindAmountText, out _);
        }

        private static bool TryParseValue(string text, out double value)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                value = 0;
                return false;
            }

            return double.TryParse(
                text.Trim(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value);
        }
    }
}