using Application.Alarm.Service;
using Application.Recipe.Models;
using Application.Recipe.Services;
using Application.Run.Operation.Device;
using Application.Run.Services;
using Application.Share.Config;
using Application.Share.Models;
using Application.Share.Params;
using Application.Share.Run.Chain;
using Application.Share.Run.GlobalMode;
using Application.Share.Run.StepAbstractions;
using Application.Workflow;
using Application.Workflow.Interfaces;
using ControlzEx.Standard;
using Database.Base.Models;
using DynamicData;
using Hardware.ControlCard.Base;
using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Services;
using Hardware.Handwheel.Services;
using Hardware.Inventer.Base;
using Hardware.Probe.Services;
using HRT.Bcl.StateMachine.Special;
using Logger;
using Prism.Events;
using Prism.Services.Dialogs;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using Stateless;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Reactive;
using System.Reactive.Concurrency;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Runtime.Remoting.Channels;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace Application.Run.ViewModels
{
    public class OperationViewModel : ReactiveObject, IDisposable
    {
        private bool _isInMachineIOView = false;
        public IEventAggregator EventAggregator { get; }

        private readonly IHandwheelService _handwheelService;
        private readonly IProbeService _probeService;
        private readonly OperationDevice _operationDevice;
        private readonly IDialogService _dialogService;

        /// <summary>当前 Forever 运行的 Operation FSM（供 GridView 挂接，勿再 new）。</summary>
        public StringSeqEventStateMachine2D OperationFsm => _operationDevice.Fsm;

        /// <summary>FSM Abort 互斥：0=空闲，1=正在/已完成一次 Abort。</summary>
        private int _abortGate;
        /// <summary>取消 FSM 自然结束监视。</summary>
        private CancellationTokenSource _fsmMonitorCts;

        private IDisposable _timerSubscription;

        private Stopwatch _stopwatch = new Stopwatch();

        [Reactive] public string TimerText { get; set; } = "00:00:00";

        private readonly object _dataLock = new object();

        private List<double> _batchList = new List<double>();
        public ObservableCollection<double> AvgList { get; } = new ObservableCollection<double>();

        private List<double> _allDataList = new List<double>();
        [Reactive] public int CurrentRound { get; set; } = 1;
        [Reactive] public double AverageOf18 { get; set; }

        private bool _isInitialCleared = false;

        private readonly object _clearLock = new object();

        [Reactive] public double FirstValue { get; set; }
        [Reactive] public double SecondValue { get; set; }
        [Reactive] public double ThirdValue { get; set; }
        [Reactive] public double MaxThick { get; set; }

        /// <summary>测高1 预分配后运行时目标厚度（T0 − 总磨量，μm）。</summary>
        [Reactive] public double TargetThick { get; set; }

        [Reactive] public double WorkAmount { get; set; }

        [Reactive] public double TotalAmount { get; set; }

        [Reactive] public double FirstOMMBaseValue { get; set; }
        [Reactive] public double SecondOMMBaseValue { get; set; }
        [Reactive] public double ThirdOMMBaseValue { get; set; }
        [Reactive] public double FourthOMMBaseValue { get; set; }

        [Reactive] public double FirstOMMWorkAmount { get; set; }
        [Reactive] public double SecondOMMWorkAmount { get; set; }
        [Reactive] public double ThirdOMMWorkAmount { get; set; }
        [Reactive] public double FourthOMMWorkAmount { get; set; }

        [Reactive] public double EscapeWheelPos { get; set; }
        [Reactive] public double ThirdGrindWheelPos { get; set; }
        [Reactive] public double SecondGrindWheelPos { get; set; }
        [Reactive] public double FirstGrindWheelPos { get; set; }
        [Reactive] public double SafetyWheelPos { get; set; }
        [Reactive] public double RapidWheelPos { get; set; }
        [Reactive] public double ReferencePos { get; set; }
        [Reactive] public double FinalPos { get; set; }
        [Reactive] public double DressTouchPos { get; set; }

        [Reactive] public bool IsAutoRunning { get; set; }

        private readonly IWorkflowService _workflow;

        private readonly IChainFactory _chainFactory;

        private readonly ICylinderManager CylinderManager;
        public IInventerService InventerService { get; }

        private readonly IVirtualKeyboardService KeyboardService;

        [Reactive] public GlobalMode CurrentGlobalMode { get; private set; }
        [Reactive] public string ButtonText { get; private set; }
        public ICommand ButtonCommand { get; }

        /// <summary>暂停/继续按钮文案（运行中为「暂停」，已暂停为「继续」）。</summary>
        [Reactive] public string PauseButtonText { get; private set; } = "暂停";

        /// <summary>主链是否处于 BCL 暂停（IsPause=true）。</summary>
        [Reactive] public bool IsFsmPaused { get; private set; }

        /// <summary>暂停按钮是否可用（Auto + FSM 路径 + 正在运行）。</summary>
        [Reactive] public bool CanPause { get; private set; }

        /// <summary>切换主链暂停/继续（BCL IsPause，不 Reset）。</summary>
        public ICommand PauseCommand { get; }

        [Reactive]
        public StepChain CarChain { get; private set; }

        [Reactive] public string CurrentCompositeStepName { get; set; }
        [Reactive] public string CurrentSubStepName { get; set; }

        [Reactive] public int DressRpm { get; set; }
        [Reactive] public int TableRpm { get; set; }
        [Reactive] public int WheelRpm { get; set; }
        [Reactive] public double Load { get; set; }
        [Reactive] public bool IsSwitchChecked { get; set; } = true;
        [Reactive] public string LabelText { get; set; } = "Vacuum";
        public IControlCard ControlCard { get; }
        public ISystemConfigManager SystemConfigManager { get; }

        private readonly IRecipeService _recipeService;
        public RecipeParameter UsingRecipeParameter => _recipeService.UsingRecipe.Parameters;

        private readonly CompositeDisposable _disposables = new CompositeDisposable();
        /// <summary>同配方本会话砂轮上限弹窗去重键。</summary>
        private string _wheelWearAlertRecipeKey;

        /// <summary>同一次 Auto 内 FailChain 弹窗去重。</summary>
        private bool _fsmFailDialogShown;

        [Reactive] public bool IsCyclic { get; set; } = true;   // 是否循环执行（默认开启）

         private bool _isRestarting = false;

        [Reactive] public double SparkOutElapsed { get; set; }
        [Reactive] public double SparkOutTotal { get; set; }

        [Reactive] public bool IsHandwareDemoPlatForm { get; set; } = false;

        [Reactive] public string CompositeStepMessage { get; set; }

        /// <summary>打开 FSM 预分配数据对话框。</summary>
        public ReactiveCommand<Unit, Unit> OpenFsmPreallocationDialogCommand { get; private set; }

        /// <summary>打开 Operation FSM 主流程弹窗。</summary>
        public ReactiveCommand<Unit, Unit> OpenOperationFsmRunDialogCommand { get; private set; }

        /// <summary>打开 Operation FSM 状态独立窗口。</summary>
        public ReactiveCommand<Unit, Unit> OpenFsmStatusWindowCommand { get; private set; }

        /// <summary>是否走 Operation FSM 主链（SoftwareConfig）。</summary>
        public bool UseOperationFsm => SystemConfigManager.SoftwareConfig.UseOperationFsm;

        /// <summary>FSM 模式下隐藏 Operation 页旧「启动自动/暂停」控件。</summary>
        public bool ShowLegacyFsmStartControls => !UseOperationFsm;

        /// <summary>Idle 且 FSM 路径时可启动。</summary>
        public bool CanStartFsm =>
            UseOperationFsm && CurrentGlobalMode == GlobalMode.Idle;

        /// <summary>Auto 且主链在跑时可停止。</summary>
        public bool CanStopFsm =>
            UseOperationFsm && CurrentGlobalMode == GlobalMode.Auto && IsAutoRunning;

        /// <summary>临时：2nd+3rd Dress 独立试跑串联（跳过开阀等水，完成后停链）。</summary>
        public ReactiveCommand<Unit, Unit> DressOnlyTrialCommand { get; private set; }

        /// <summary>FSM 状态窗口单例（避免重复打开）。</summary>
        private Views.OperationFsmWindow _fsmStatusWindow;

        [Reactive] public double EscapeDisplay { get; set; }

        [Reactive] public bool FirstProductExits { get; set; } = true;

        [Reactive] public bool SecondProductExits { get; set; } = true;

        [Reactive] public bool ThirdProductExits { get; set; } = true;


        private const int VacuumReleaseTimeoutMs = 10000;

        private int VacuumReleaseDelayMs =>
            SystemConfigManager?.OperationConfig?.VacuumOffPioDelayTimeMs > 0
                ? SystemConfigManager.OperationConfig.VacuumOffPioDelayTimeMs
                : 3000;

        private const int GeneralCleaningWaterDetectionOpenTimeoutMs = 30000;

        private const int InventerFrequencyReachedTimeoutMs = 30000;

        public ICommand ShowKeyboardCommand { get; }

        [Reactive] public bool IsVacuumPumpAlarm { get; set; }
        [Reactive] public string VacuumAlarmMessage { get; set; }

        private readonly IAlarmService _alarmService;

        [Reactive] public bool IsDressCompositeRunning { get; set; }


        #region 真空相关内部类和字段

        private class VacuumChannel
            {
                public readonly CylinderType Valve;
                public readonly DI PressureDi;
                public readonly string Name;

                public VacuumChannel(CylinderType valve, DI pressureDi, string name)
                {
                    Valve = valve;
                    PressureDi = pressureDi;
                    Name = name;
                }
            }
        private class VacuumStartChannel
        {
            public CylinderType MainValve { get; }
            public CylinderType PressureGauge { get; }
            public CylinderType BreakValve { get; }
            public DI PressureDi { get; }
            public string Name { get; }
            public int PumpIndex { get; }

            public VacuumStartChannel(CylinderType mainValve, CylinderType pressureGauge,
                CylinderType breakValve, DI pressureDi, string name, int pumpIndex)
            {
                MainValve = mainValve;
                PressureGauge = pressureGauge;
                BreakValve = breakValve;
                PressureDi = pressureDi;
                Name = name;
                PumpIndex = pumpIndex;
            }
        }
            private class VacuumStopChannel
            {
                public CylinderType MainValve { get; }
                public CylinderType PressureGauge { get; }
                public CylinderType BreakValve { get; }
                public DI PressureDi { get; }
                public string Name { get; }
                public int PumpIndex { get; }

                public VacuumStopChannel(CylinderType mainValve, CylinderType pressureGauge, 
                    CylinderType breakValve, DI pressureDi, string name, int pumpIndex)
                {
                    MainValve = mainValve;
                    PressureGauge = pressureGauge;
                    BreakValve = breakValve;
                    PressureDi = pressureDi;
                    Name = name;
                    PumpIndex = pumpIndex; 
                }
            }

            private static readonly VacuumStartChannel[] vacuumStartChannels = new[]
                    {
                        new VacuumStartChannel(
                            CylinderType.VacuumMainControlValve1_Sol,
                            CylinderType.VacuumPressureGauge1_Sol,
                            CylinderType.TurntableVacuum1Break_Sol,
                            DI.PanelVacuumPressureGauge1_Vacuum1,
                            "1",1),
                        new VacuumStartChannel(
                            CylinderType.VacuumMainControlValve2_Sol,
                            CylinderType.VacuumPressureGauge2_Sol,
                            CylinderType.TurntableVacuum2Break_Sol,
                            DI.PanelVacuumPressureGauge2_Vacuum2,
                            "2",2),
                        new VacuumStartChannel(
                            CylinderType.VacuumMainControlValve3_Sol,
                            CylinderType.VacuumPressureGauge3_Sol,
                            CylinderType.TurntableVacuum3Break_Sol,
                            DI.PanelVacuumPressureGauge3_Vacuum3,
                            "3",3),
                    };
                    


        private static readonly VacuumStopChannel[] vacuumStopChannels = new[]
            {
                new VacuumStopChannel(
                    CylinderType.VacuumMainControlValve1_Sol,
                    CylinderType.VacuumPressureGauge1_Sol,
                    CylinderType.TurntableVacuum1Break_Sol,
                    DI.PanelVacuumPressureGauge1_Vacuum1,
                    "1",1
                ),
                new VacuumStopChannel(
                    CylinderType.VacuumMainControlValve2_Sol,
                    CylinderType.VacuumPressureGauge2_Sol,
                    CylinderType.TurntableVacuum2Break_Sol,
                    DI.PanelVacuumPressureGauge2_Vacuum2,
                    "2",2
                ),
                new VacuumStopChannel(
                    CylinderType.VacuumMainControlValve3_Sol,
                    CylinderType.VacuumPressureGauge3_Sol,
                    CylinderType.TurntableVacuum3Break_Sol,
                    DI.PanelVacuumPressureGauge3_Vacuum3,
                    "3",3
                )
            };



        private readonly Dictionary<int, bool> _isVacuumBuilding = new Dictionary<int, bool>
                {
                    { 1, false },
                    { 2, false },
                    { 3, false }
                };

        private readonly ConcurrentDictionary<int, bool> _isVacuumBreaking = new ConcurrentDictionary<int, bool>();

        private IDisposable VacuumStartSubscription;   
        private IDisposable VacuumBreakSubscription;  


        #endregion

        #region 累加运行时间部分

        private double _accumulatedSeconds = 0;           // 已累计的秒数（历史记录）
         private DateTime? _currentRunStartTime;           // 当前处于 Running 状态的开始时刻
         private readonly ObservableAsPropertyHelper<string> _totalRunTimeDisplay;
         public string TotalRunTimeDisplay => _totalRunTimeDisplay.Value;

        #endregion

        #region 累加空闲时间部分

        private double _accumulatedIdleSeconds = 0;
        private DateTime? _idleStartTime;
        private readonly ObservableAsPropertyHelper<string> _totalIdleTimeDisplay;
        public string TotalIdleTimeDisplay => _totalIdleTimeDisplay.Value;

        #endregion

        #region Dress指示灯和文字

        [Reactive] public bool IsFirstDressActive { get; set; }
        [Reactive] public bool IsFirstDressCompleted { get; set; }


        [Reactive] public bool IsSecondDressActive { get; set; }
        [Reactive] public bool IsSecondDressCompleted { get; set; }

        [Reactive] public bool IsThirdDressActive { get; set; }
        [Reactive] public bool IsThirdDressCompleted { get; set; }

        #endregion

        #region 急停相关
        
            private bool _isEmergencyProcessing = false;
            private readonly object _emergencyLock = new object();

        #endregion

        #region DressCoolant相关

        private IDisposable _dressCoolantStartSubscription;
        private IDisposable _dressCoolantStopSubscription;

        #endregion

        #region ClearWater相关

        private IDisposable _ClearWaterStartSubscription;
        private IDisposable _ClearWaterStopSubscription;

        #endregion

        #region Coolant相关

        private IDisposable _CoolantStartSubscription;
        private IDisposable _CoolantStopSubscription;

        #endregion

        #region AirDamper相关

        private IDisposable _AirDamperStartSubscription;
        private IDisposable _AirDamperStopSubscription;

        #endregion

        [Reactive] public double BeforeOMMWheelCurentPos { get; set; }

        private async Task StartSparkOutTimerAsync(CancellationToken ct, double totalSeconds)
        {
            SparkOutTotal = totalSeconds;
            SparkOutElapsed = 0;
            var sw = Stopwatch.StartNew();
            while (!ct.IsCancellationRequested && sw.Elapsed.TotalSeconds < totalSeconds)
            {
                SparkOutElapsed = sw.Elapsed.TotalSeconds;
                await Task.Delay(100, ct);
            }
            if (!ct.IsCancellationRequested)
                SparkOutElapsed = totalSeconds;
        }
 
        private bool CheckPreAutoConditions(out string errorMessage)
        {
            errorMessage = null;

     
            if (UsingRecipeParameter == null || UsingRecipeParameter.TotalGrindAmount <= 0)
            {
                errorMessage = "配方参数无效，请先下载配方。";
                return false;
            }
      
            if (!ControlCard.Initialized)
            {
                errorMessage = "控制卡未初始化，无法启动自动流程。";
                return false;
            }

            if(!IsHandwareDemoPlatForm)
            {
                if (!ControlCard.IsSafetyDoorFullyClosed)
                {
                    errorMessage = "安全门未关闭，无法启动自动流程。";
                    return false;
                }
            }
           
            return true;
        }

        private void ApplyHardwarePlatformSettings()
        {
            IsHandwareDemoPlatForm = SystemConfigManager.SoftwareConfig.IsHandwareDemoPlatForm;
            InventerService.IsHandwareDemoPlatForm = IsHandwareDemoPlatForm;
            Logs.LogInfo($"硬件平台模式: {(IsHandwareDemoPlatForm ? "Demo演示" : "生产")}");
        }

        private async Task EnsureBaselineRecipeLoadedAsync()
        {
            try
            {
                await _recipeService.EnsureBaselineRecipeAsync();
                RebuildCarChain();
            }
            catch (Exception ex)
            {
                Logs.LogError($"加载基线配方失败: {ex.Message}");
            }
        }

        private async Task<bool> EnsureHandlerTransferSafeAsync(CancellationToken ct)
        {
            if (IsHandwareDemoPlatForm)
                return true;

            return await WaitForConditionAsync(
                () => ControlCard.IOEntity[DI.HandlerTransferSafetyDetection].Value,
                5000,
                "Handler移载安全检测未就绪(DI32)",
                ct);
        }

        private async Task<bool> MoveTableToPositionAsync(double targetPos, CancellationToken ct, string label)
        {
            var speed = SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Table]?.RunSpeed ?? 10;
            ControlCard.SetSpeed(AxisType.Table, speed);
            var ok = await ControlCard.MoveAbsoluteAsync(AxisType.Table, targetPos, ct);
            if (!ok)
                Logs.LogError($"转台移动到{label}失败: {targetPos:F3}");
            else
                Logs.LogInfo($"转台已到达{label}: {targetPos:F3}");
            return ok;
        }

        /// <summary>软按钮：Idle 启动 FSM；Auto 走 Abort 硬收后回 Idle（不用 IsPause 翻转）。</summary>
        private async Task ExecuteAsync()
        {
            var mode = _workflow.GlobalModeController.CurrentMode;
            if (mode == GlobalMode.Idle)
            {
                await StartFsmCoreAsync();
                return;
            }

            if (mode == GlobalMode.Auto)
            {
                if (SystemConfigManager.SoftwareConfig.UseOperationFsm)
                    await AbortOperationAsync("UI停止");
                else
                    await StopAllAndResetAsync();

                StopTimer();
                _workflow.GlobalModeController.Fire(GlobalTrigger.EnterIdle);
                return;
            }

            if (mode == GlobalMode.Manual)
                _workflow.GlobalModeController.Fire(GlobalTrigger.EnterIdle);
        }

        /// <summary>临时：2nd+3rd Dress 独立试跑串联（跳过开阀等水，2nd 写 Persist 后立刻接 3rd）。</summary>
        private Task DressOnlyTrialAsync()
        {
            if (_workflow.GlobalModeController.CurrentMode != GlobalMode.Idle)
            {
                Logs.LogWarning("[Dress] 独立试跑：须 Idle 状态");
                return Task.CompletedTask;
            }

            if (!SystemConfigManager.SoftwareConfig.UseOperationFsm)
            {
                Logs.LogError("[Dress] 独立试跑：须 UseOperationFsm=true");
                return Task.CompletedTask;
            }

            if (!_operationDevice.StartDressOnly(2, chainTo3rd: true))
            {
                Logs.LogError("[OperationFsm] StartDressOnly 失败");
                return Task.CompletedTask;
            }

            IsAutoRunning = true;
            StartTimer();
            ResetPauseUiState();
            _workflow.GlobalModeController.Fire(GlobalTrigger.EnterAuto);
            StartFsmCompletionMonitor();
            Logs.LogInfo("[OperationFsm] Dress 独立试跑已启动（2nd+3rdDress 串联，跳过开阀等水）");
            return Task.CompletedTask;
        }

        /// <summary>供主流程弹窗调用：Idle 启动 FSM。</summary>
        public async Task StartFsmFromUiAsync()
        {
            if (!CanStartFsm)
            {
                Logs.LogWarning("[OperationFsmRun] 启动被拒绝：非 Idle 或未启用 FSM");
                return;
            }

            await StartFsmCoreAsync();
        }

        /// <summary>供主流程弹窗调用：Auto 停止并硬收。</summary>
        public async Task StopFsmFromUiAsync()
        {
            if (!CanStopFsm)
            {
                Logs.LogWarning("[OperationFsmRun] 停止被拒绝：非 Auto 或未在跑");
                return;
            }

            await AbortOperationAsync("UI停止");
            StopTimer();
            _workflow.GlobalModeController.Fire(GlobalTrigger.EnterIdle);
        }

        /// <summary>暂停/继续切换：仅 BCL IsPause，不改 GlobalMode、不 Abort。</summary>
        public Task ToggleFsmPauseAsync()
        {
            if (!SystemConfigManager.SoftwareConfig.UseOperationFsm)
                return Task.CompletedTask;

            if (!_operationDevice.IsFsmPaused)
            {
                _operationDevice.PauseAuto();
                IsFsmPaused = true;
                PauseButtonText = "继续";
                Logs.LogInfo("[OperationFsmRun] 暂停");
            }
            else
            {
                _fsmFailDialogShown = false;
                _operationDevice.ResumeAuto();
                IsFsmPaused = false;
                PauseButtonText = "暂停";
                Logs.LogInfo("[OperationFsmRun] 继续");
            }

            return Task.CompletedTask;
        }

        private async Task StartFsmCoreAsync()
        {
            TryAlertWheelWearLimitIfNeeded();
            if (!_operationDevice.StartAuto())
            {
                Logs.LogError("[OperationFsm] StartAuto 失败");
                return;
            }

            IsAutoRunning = true;
            StartTimer();
            ResetPauseUiState();
            _workflow.GlobalModeController.Fire(GlobalTrigger.EnterAuto);
            StartFsmCompletionMonitor();
            Logs.LogInfo("[OperationFsm] 已启动");
            await Task.CompletedTask;
        }

        /// <summary>复位暂停按钮 UI（Abort 或重新启动后）；并清 FailChain 弹窗去重。</summary>
        private void ResetPauseUiState()
        {
            IsFsmPaused = false;
            PauseButtonText = "暂停";
            _fsmFailDialogShown = false;
        }

        /// <summary>刷新暂停按钮可用性。</summary>
        private void UpdateCanPause()
        {
            CanPause = CurrentGlobalMode == GlobalMode.Auto
                && IsAutoRunning
                && SystemConfigManager.SoftwareConfig.UseOperationFsm;
        }

        /// <summary>打开/激活 FSM 状态窗口，挂接已 Forever 的 OperationFsm。</summary>
        private void OpenFsmStatusWindow()
        {
            if (OperationFsm == null)
            {
                Logs.LogWarning("[OperationFsm] 状态窗口：Fsm 尚未挂接");
                return;
            }

            if (_fsmStatusWindow != null)
            {
                if (_fsmStatusWindow.IsLoaded)
                {
                    _fsmStatusWindow.Activate();
                    return;
                }

                _fsmStatusWindow = null;
            }

            var owner = System.Windows.Application.Current?.MainWindow;
            _fsmStatusWindow = new Views.OperationFsmWindow(OperationFsm);
            _fsmStatusWindow.Show();
        }

        private void UpdateButtonText(GlobalMode mode)
        {
            switch (mode)
            {
                case GlobalMode.Idle: ButtonText = "启动自动";  break;
                case GlobalMode.Auto: ButtonText = "停止"; break;
                case GlobalMode.Manual: ButtonText = "切空闲"; break;
                default: ButtonText = "未知"; break;
            }
        }

        private async Task SetThreeColorLightAsync(ThreeColorLightState state)
        {
         
            var yellow = CylinderManager.GetCylinder(CylinderType.ThreeColorLight_Yellow);
            var green  = CylinderManager.GetCylinder(CylinderType.ThreeColorLight_Green);
            var red    = CylinderManager.GetCylinder(CylinderType.ThreeColorLight_Red);

            switch (state)
            {
       
                case ThreeColorLightState.Green:
                    await yellow.RetractAsync();
                    await green.ExtendAsync();
                    await red.RetractAsync();
                    break;
                case ThreeColorLightState.Red:
                    await yellow.RetractAsync();
                    await green.RetractAsync();
                    await red.ExtendAsync();
                    break;
                case ThreeColorLightState.Yellow:
                  default:
                   await yellow.ExtendAsync();
                   await green.RetractAsync();
                   await red.RetractAsync();
                   break;
             }
        }

        private async Task UpdateThreeColorLights(GlobalMode mode)
        {
            switch (mode)
            {
                case GlobalMode.Idle:
                    await SetThreeColorLightAsync(ThreeColorLightState.Yellow);
                    break;
                case GlobalMode.Auto:
                    await SetThreeColorLightAsync(ThreeColorLightState.Green);
                    break;
                case GlobalMode.Manual: 
                    await SetThreeColorLightAsync(ThreeColorLightState.Yellow); break;
                default:
                    await SetThreeColorLightAsync(ThreeColorLightState.Yellow); break;
            }
        }

        public void SetPlatFormLight(PlatFormColor color, Level level)
        {
            ControlCard.SetPlatFormLight(color, level);
        }

        private void StartTimer()
        {
            _timerSubscription?.Dispose();
            _stopwatch.Restart();
            _timerSubscription = Observable.Interval(TimeSpan.FromSeconds(1))
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(_ =>
                {
                    if (_stopwatch.IsRunning)
                        TimerText = _stopwatch.Elapsed.ToString(@"hh\:mm\:ss");
                });
        }

        private void StopTimer()
        {
            _stopwatch.Stop();
            _timerSubscription?.Dispose();
            _timerSubscription = null;
        }

   
        private async Task ResetHardwareStateAsync()
        {
            try
            {
                
                if (IsHandwareDemoPlatForm)
                {
                   
                        foreach (PlatFormColor color in Enum.GetValues(typeof(PlatFormColor)))
                        {
                            SetPlatFormLight(color, Level.Close);
                        }
                    
                }
                else
                {
                   
                    //await CylinderManager.GetCylinder(CylinderType.OMMDoor).RetractAsync();

                    await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).RetractAsync();
                }
                    
            
            }
            catch (Exception ex)
            {
                Logs.LogWarning($"复位硬件状态时发生异常: {ex.Message}");
            }
        }

        private async Task StopAllAndResetAsync()
        {
            Logs.LogInfo("StopAllAndResetAsync 开始");
            CarChain?.Stop();
            ControlCard.StopAxis(StopMode.紧急停止);
            await InventerService.FreeStopAsync();

            if (CarChain != null && CarChain.State != ChainState.Idle)
            {
                try
                {
                    await CarChain.StateObservable
                        .FirstAsync(state => state == ChainState.Idle)
                        .Timeout(TimeSpan.FromSeconds(3));
                }
                catch (TimeoutException)
                {
                    Logs.LogWarning("等待链条变为 Idle 超时");
                }
            }

            if (CarChain != null && CarChain.State == ChainState.Error)
            {
                Logs.LogInfo("链条处于 Error 状态，执行 Stop 转换");
                CarChain.Stop();
                await Task.Delay(100);
            }

           
            await ResetHardwareStateAsync();
            ResetOperationUiState();

            await Task.Delay(250);
            Logs.LogInfo($"StopAllAndResetAsync 完成，链条状态 = {CarChain?.State}");
        }

        /// <summary>后台监视 FSM 自然结束：回 Idle；若已走 Abort 则跳过。</summary>
        private void StartFsmCompletionMonitor()
        {
            _fsmMonitorCts?.Cancel();
            _fsmMonitorCts?.Dispose();
            _fsmMonitorCts = new CancellationTokenSource();
            var ct = _fsmMonitorCts.Token;

            Task.Run(async () =>
            {
                try
                {
                    while (!ct.IsCancellationRequested)
                    {
                        var fsm = OperationFsm;
                        if (fsm != null
                            && fsm.CurrentMainState == "结束"
                            && fsm.CurrentState == "退出")
                        {
                            break;
                        }

                        if (_workflow.GlobalModeController.CurrentMode != GlobalMode.Auto
                            || !IsAutoRunning)
                        {
                            return;
                        }

                        await Task.Delay(200, ct).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                if (ct.IsCancellationRequested)
                    return;
                if (Volatile.Read(ref _abortGate) != 0)
                {
                    Logs.LogInfo("[OperationFsm] 监视：检测到 Abort 已执行，跳过自然结束收尾");
                    return;
                }

                RxApp.MainThreadScheduler.Schedule(() =>
                {
                    if (Volatile.Read(ref _abortGate) != 0)
                        return;
                    if (_workflow.GlobalModeController.CurrentMode != GlobalMode.Auto)
                    {
                        Logs.LogInfo($"[OperationFsm] 监视：模式已非 Auto ({_workflow.GlobalModeController.CurrentMode})，跳过");
                        return;
                    }

                    Logs.LogInfo("[OperationFsm] 监视：FSM 自然结束，回 Idle（不二次硬收，可能已 UnLoading）");
                    StopTimer();
                    ResetOperationUiState();
                    _workflow.GlobalModeController.Fire(GlobalTrigger.EnterIdle);
                    IsAutoRunning = false;
                });
            }, ct);
        }

        /// <summary>
        /// FSM 统一中止：先 StopAuto 再硬收（停转/关阀/四探针缩回→OMM 等待位→关 OMM 门→三路破真空→Wheel/Dress 等待位）。
        /// </summary>
        private async Task AbortOperationAsync(string reason)
        {
            if (Interlocked.CompareExchange(ref _abortGate, 1, 0) != 0)
            {
                Logs.LogInfo($"[OperationAbort] 已在进行中，忽略重复请求 reason={reason}");
                return;
            }

            try
            {
                Logs.LogInfo($"[OperationAbort] 开始 reason={reason}");

                try
                {
                    _fsmMonitorCts?.Cancel();
                }
                catch (Exception ex)
                {
                    Logs.LogWarning($"[OperationAbort] 取消监视异常: {ex.Message}");
                }

                Logs.LogInfo("[OperationAbort] StopAuto(wait=true)…");
                _operationDevice.StopAuto(wait: true);
                _operationDevice.Motion.Reset();
                _operationDevice.CylinderSync.Reset();
                _operationDevice.InverterSync.Reset();
                _operationDevice.VacuumSync.Reset();
                try
                {
                    _operationDevice.PlcHandler?.ClearAllHandshakeOutputsBestEffort();
                }
                catch (Exception ex)
                {
                    Logs.LogError($"[OperationAbort] 清PLC握手OUT异常: {ex.Message}");
                }
                Logs.LogInfo("[OperationAbort] StopAuto 完成，Sync 已 Reset");

                if (IsHandwareDemoPlatForm)
                {
                    Logs.LogInfo("[OperationAbort] Demo：跳过硬收轴阀");
                    await ResetHardwareStateAsync();
                    ResetOperationUiState();
                    Logs.LogInfo("[OperationAbort] 完成（Demo）");
                    return;
                }

                await AbortHardwareToSafeStateAsync();
                ResetOperationUiState();
                Logs.LogInfo("[OperationAbort] 完成 reason=" + reason);
            }
            catch (Exception ex)
            {
                Logs.LogError($"[OperationAbort] 异常: {ex.Message}");
                try { ResetOperationUiState(); } catch { /* ignore */ }
            }
            finally
            {
                IsAutoRunning = false;
                ResetPauseUiState();
                Interlocked.Exchange(ref _abortGate, 0);
            }
        }

        /// <summary>测高安全序：关 OMM 门前须四探针缩回且 OMM 在等待位（与 FSM 收尾一致）。</summary>
        private const double AbortWaitPositionToleranceUm = 5.0;

        private static readonly CylinderType[] MeasureProbeCylinders =
        {
            CylinderType.HeightMeasurementProbe1_Sol,
            CylinderType.HeightMeasurementProbe2_Sol,
            CylinderType.HeightMeasurementProbe3_Sol,
            CylinderType.HeightMeasurementProbe4_Sol
        };

        /// <summary>硬收：急停→停主轴/转台→关水路→四探针缩回→OMM 回等待位→关 OMM 门→三路破真空→Wheel/Dress 回等待位。</summary>
        private async Task AbortHardwareToSafeStateAsync()
        {
            try
            {
                Logs.LogInfo("[OperationAbort] 全轴紧急停止");
                ControlCard.StopAxis(StopMode.紧急停止);
            }
            catch (Exception ex)
            {
                Logs.LogError($"[OperationAbort] 全轴急停失败: {ex.Message}");
            }

            try
            {
                Logs.LogInfo("[OperationAbort] 停转台");
                await ControlCard.StopAxisAsync(AxisType.Table);
            }
            catch (Exception ex)
            {
                Logs.LogError($"[OperationAbort] 停转台失败: {ex.Message}");
            }

            try
            {
                Logs.LogInfo("[OperationAbort] 停 DressTurn");
                await ControlCard.StopAxisAsync(AxisType.DressTurn);
            }
            catch (Exception ex)
            {
                Logs.LogError($"[OperationAbort] 停 DressTurn 失败: {ex.Message}");
            }

            try
            {
                Logs.LogInfo("[OperationAbort] 主轴 FreeStop");
                await InventerService.FreeStopAsync();
                Logs.LogInfo("[OperationAbort] 主轴 FreeStop 完成");
            }
            catch (Exception ex)
            {
                Logs.LogError($"[OperationAbort] 主轴 FreeStop 失败: {ex.Message}");
            }

            var coolantValves = new[]
            {
                CylinderType.TurntableCleaningValve_Sol,
                CylinderType.SurfaceCleaningValve_Sol,
                CylinderType.SpindleCleaningValve_Sol,
                CylinderType.SuctionCupCleaningValve_Sol,
                CylinderType.DressingToolCleaningValve_Sol,
                CylinderType.MainControlValve_Sol
            };
            foreach (var valve in coolantValves)
            {
                try
                {
                    Logs.LogInfo($"[OperationAbort] 关阀 {valve}");
                    await CylinderManager.GetCylinder(valve).RetractAsync();
                }
                catch (Exception ex)
                {
                    Logs.LogError($"[OperationAbort] 关阀失败 {valve}: {ex.Message}");
                }
            }

            var probesRetracted = false;
            try
            {
                Logs.LogInfo("[OperationAbort] 测高安全序：四探针缩回发令");
                probesRetracted = await ExecuteProbeActionAsync("Up");
                if (probesRetracted)
                    Logs.LogInfo("[OperationAbort] 测高安全序：四探针已缩回");
                else
                    Logs.LogError("[OperationAbort] 测高安全序：四探针缩回未到位");
            }
            catch (Exception ex)
            {
                Logs.LogError($"[OperationAbort] 测高安全序：四探针缩回异常: {ex.Message}");
            }

            var ommWaitPos = SystemConfigManager.OMMAxisParams.等待位;
            var ommAtWait = false;
            if (probesRetracted)
            {
                ommAtWait = await AbortMoveAxisToWaitAsync(AxisType.OMM, ommWaitPos);
                if (ommAtWait)
                {
                    var ommActual = ControlCard.GetActualPosition((ushort)AxisType.OMM);
                    Logs.LogInfo(
                        $"[OperationAbort] 测高安全序：OMM 已到等待位 pos={ommActual:F1} target={ommWaitPos:F1}");
                }
                else
                {
                    var ommActual = ControlCard.GetActualPosition((ushort)AxisType.OMM);
                    Logs.LogError(
                        $"[OperationAbort] 测高安全序：OMM 回等待位失败 actual={ommActual:F1} target={ommWaitPos:F1}");
                }
            }

            if (probesRetracted && ommAtWait)
            {
                try
                {
                    Logs.LogInfo("[OperationAbort] 关 OMMDoor");
                    var doorOk = await CylinderManager.GetCylinder(CylinderType.OMMDoor).RetractAsync();
                    if (!doorOk)
                        Logs.LogError("[OperationAbort] 关 OMMDoor 失败（RetractAsync 返回 false）");
                }
                catch (Exception ex)
                {
                    Logs.LogError($"[OperationAbort] 关 OMMDoor 失败: {ex.Message}");
                }
            }
            else
            {
                var ommActual = ControlCard.GetActualPosition((ushort)AxisType.OMM);
                Logs.LogError(
                    $"[OperationAbort] 测高安全序门禁失败，跳过关门：probesRetracted={probesRetracted} " +
                    $"ommAtWait={ommAtWait} ommActual={ommActual:F1} ommTarget={ommWaitPos:F1}");
            }

            Logs.LogInfo("[OperationAbort] 三路破真空开始");
            try
            {
                var vacuumResult = await VacuumStopAsync(CancellationToken.None);
                if (vacuumResult == StepResult.Success)
                    Logs.LogInfo("[OperationAbort] 三路破真空完成");
                else
                    Logs.LogError("[OperationAbort] 三路破真空部分或全部失败");
            }
            catch (Exception ex)
            {
                Logs.LogError($"[OperationAbort] 三路破真空异常: {ex.Message}");
            }

            await Task.Delay(200);

            await AbortMoveAxisToWaitAsync(AxisType.Wheel, SystemConfigManager.WheelAxisParams.等待位);
            if (!ommAtWait)
                await AbortMoveAxisToWaitAsync(AxisType.OMM, ommWaitPos);
            await AbortMoveAxisToWaitAsync(AxisType.Dress, SystemConfigManager.DressAxisParams.等待位);

            Logs.LogInfo("[OperationAbort] 内门保持不动（挡水，不抬升）");
        }

        /// <summary>Abort 时单轴回等待位；急停后先 Resume/Enable，失败只记日志并返回 false。</summary>
        private async Task<bool> AbortMoveAxisToWaitAsync(AxisType axis, double waitPos)
        {
            var speed = SystemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.RunSpeed ?? 0;
            if (speed <= 0)
            {
                Logs.LogWarning($"[OperationAbort] {axis} RunSpeed≤0，跳过回等待位");
                return false;
            }

            try
            {
                var actualBefore = ControlCard.GetActualPosition((ushort)axis);
                if (Math.Abs(actualBefore - waitPos) <= AbortWaitPositionToleranceUm)
                {
                    Logs.LogInfo(
                        $"[OperationAbort] {axis} 已在等待位容差内 actual={actualBefore:F1} target={waitPos:F1}");
                    return true;
                }

                Logs.LogInfo($"[OperationAbort] {axis} 回等待位 target={waitPos:F1} speed={speed:F0}");
                ControlCard.AxisResume(axis);
                ControlCard.AxisEnable(axis, true);
                ControlCard.SetSpeed(axis, speed);
                var ok = await ControlCard.MoveAbsoluteAsync(axis, waitPos);
                var actual = ControlCard.GetActualPosition((ushort)axis);
                if (ok && Math.Abs(actual - waitPos) <= AbortWaitPositionToleranceUm)
                {
                    Logs.LogInfo($"[OperationAbort] {axis} 已到等待位 actual={actual:F1} target={waitPos:F1}");
                    return true;
                }

                Logs.LogError(
                    $"[OperationAbort] {axis} 回等待位失败 moveOk={ok} actual={actual:F1} target={waitPos:F1}");
                return false;
            }
            catch (Exception ex)
            {
                Logs.LogError($"[OperationAbort] {axis} 回等待位异常: {ex.Message}");
                return false;
            }
        }

        /// <summary>停止/自然结束后复位界面与测高缓存（不含硬件）。</summary>
        private void ResetOperationUiState()
        {
            lock (_clearLock)
            {
                _isInitialCleared = false;
                AvgList.Clear();
                _allDataList.Clear();
                _batchList.Clear();
            }
            AverageOf18 = 0;
            CurrentRound = 1;
            MaxThick = 0;
            TargetThick = 0;
            WorkAmount = 0;
            TimerText = "00:00:00";
            _stopwatch.Reset();
            _timerSubscription?.Dispose();
            _timerSubscription = null;
            IsFirstDressActive = false;
            IsFirstDressCompleted = false;
            IsSecondDressActive = false;
            IsSecondDressCompleted = false;
            IsThirdDressActive = false;
            IsThirdDressCompleted = false;
            CurrentCompositeStepName = "";
            CurrentSubStepName = "";
            RebuildCarChain();
        }

        private StepChain BuildCarChain()
        {

            #region LoadingCompositeStep
            var LoadingSubSteps = new List<StepBase>();
            LoadingSubSteps.Add(new FuncStep("LoadInit", async ct => await LoadInitAsync(ct)));
            if(!IsHandwareDemoPlatForm)
            {
                LoadingSubSteps.Add(new FuncStep("Vacuum", async ct => await VacuumStartAsync(ct)));
            }
         
            var LoadingCompositeStep = new CompositeStep("Loading", LoadingSubSteps);
            LoadingCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region FirstMeasureCompositeStep
              var FirstMeasureCompositeStep = BuildMeasureCompositeStep("1st Measure", true);
            #endregion

            #region OriginCompositeStep
            var originSubSteps = new List<StepBase>();
            originSubSteps.Add(new FuncStep("主轴转动", async ct => await SpindleRotateAsync(ct)));
            originSubSteps.Add(new FuncStep("转台转动", async ct => await TableRotateAsync(ct)));
            originSubSteps.Add(new FuncStep("转台清洗水阀打开", async ct => await TurntableCleaningValve_SolOpenAsync(ct)));
            var OriginCompositeStep = new CompositeStep("Origin", originSubSteps);
            OriginCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region RapidCompositeStep
            var RapidSubSteps = new List<StepBase>();
            RapidSubSteps.Add(new FuncStep("Wheel轴Rapid", async ct => await WheelRapidAsync(ct)));
            var RapidCompositeStep = new CompositeStep("Rapid", RapidSubSteps);
            RapidCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region SafetyCompositeStep
            var SafetySubSteps = new List<StepBase>();
            SafetySubSteps.Add(new FuncStep("Wheel轴Safety", async ct => await WheelSafetyAsync(ct)));
            var SafetyCompositeStep = new CompositeStep("Safety", SafetySubSteps);
            SafetyCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region FirstGrindCompositeStep
            var FirstGrindSubSteps = new List<StepBase>();
            FirstGrindSubSteps.Add(new FuncStep("FirstGrind", async ct => await WheelFirstGrindAsync(ct)));
            var FirstGrindCompositeStep = new CompositeStep("1st Grind", FirstGrindSubSteps);
            FirstGrindCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region FirstSparkOutCompositeStep
            var FirstSparkOutSubSteps = new List<StepBase>();
            FirstSparkOutSubSteps.Add(new FuncStep("FirstSparkOut", async ct => await WheelFirstSparkOutAsync(ct)));
            FirstSparkOutSubSteps.Add(new FuncStep("TableZero", async ct => await TableZeroAsync(ct)));
            var FirstSparkOutCompositeStep = new CompositeStep("1st SparkOut", FirstSparkOutSubSteps);
            FirstSparkOutCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region SecondMeasureCompositeStep
               var SecondCompositeStep = BuildMeasureCompositeStep("2nd Measure");
            #endregion
             
            #region DressCompositeSteps
            var DressSubSteps = new List<StepBase>();
            DressSubSteps.Add(new FuncStep("Wheel轴变速UpToDressPos", async ct => await WheelChangeSpeedAndPosAsync(ct)));
            DressSubSteps.Add(new FuncStep("DressStartCoolant", async ct => await DressStartCoolantAsync(ct)));
            DressSubSteps.Add(new FuncStep("Dress轴TurnAndUpToDressTouchPos", async ct => await DressStartTurnAndUpAsync(ct)));
            DressSubSteps.Add(new FuncStep("Dress轴DressWear", async ct => await DressWearAsync(ct)));
            DressSubSteps.Add(new FuncStep("DressStopCoolant", async ct => await DressStopCoolantAsync(ct)));
            DressSubSteps.Add(new FuncStep("Wheel轴Dress轴回位", async ct => await WheelDressBackAsync(ct)));
            DressSubSteps.Add(new FuncStep("Wheel轴Dress轴变速", async ct => await WheelDressChangeSpeedAsync(ct)));
            var DressCompositeStep = new CompositeStep("2nd Dress", DressSubSteps);
            DressCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region SecondGrindCompositeStep
            var SecondGrindSubSteps = new List<StepBase>();
            SecondGrindSubSteps.Add(new FuncStep("2ndChangeSpeed", async ct => await SecondWheelTableChangeSpeedAsync(ct)));
            SecondGrindSubSteps.Add(new FuncStep("SecondGrind", async ct => await WheelSecondGrindAsync(ct)));
            var SecondGrindCompositeStep = new CompositeStep("2nd Grind", SecondGrindSubSteps);
            SecondGrindCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region SecondSparkOutCompositeStep
            var SecondSparkOutSubSteps = new List<StepBase>();
            SecondSparkOutSubSteps.Add(new FuncStep("SecondSparkOut", async ct => await WheelSecondSparkOutAsync(ct)));
            SecondSparkOutSubSteps.Add(new FuncStep("TableZero", async ct => await TableZeroAsync(ct)));
            var SecondSparkOutCompositeStep = new CompositeStep("2nd SparkOut", SecondSparkOutSubSteps);
            SecondSparkOutCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region ThirdMeasureCompositeStep
              var ThirdCompositeStep = BuildMeasureCompositeStep("3rd Measure");
            #endregion

            #region ThirdGrindCompositeStep
            var ThirdGrindSubSteps = new List<StepBase>();
     
            ThirdGrindSubSteps.Add(new FuncStep("3rd OMMBackToPos", async ct => await WheelAfter3rdOMMBackToPosAsync(ct)));
            ThirdGrindSubSteps.Add(new FuncStep("3rd ChangeSpeed", async ct => await ThirdWheelTableChangeSpeedAsync(ct)));
            ThirdGrindSubSteps.Add(new FuncStep("ThirdGrind", async ct => await WheelThirdGrindAsync(ct)));
            var ThirdGrindCompositeStep = new CompositeStep("3rd Grind", ThirdGrindSubSteps);
            ThirdGrindCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region ThirdSparkOutCompositeStep
            var ThirdSparkOutSubSteps = new List<StepBase>();
            ThirdSparkOutSubSteps.Add(new FuncStep("ThirdSparkOut", async ct => await WheelThirdSparkOutAsync(ct)));
            ThirdSparkOutSubSteps.Add(new FuncStep("TableZero", async ct => await TableZeroAsync(ct)));
            var ThirdSparkOutCompositeStep = new CompositeStep("3rd SparkOut", ThirdSparkOutSubSteps);
            ThirdSparkOutCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region EscapeCompositeStep
            var EscapeSubSteps = new List<StepBase>();

            EscapeSubSteps.Add(new FuncStep("Escape", async ct => await WheelEscapeAsync(ct)));

            var EscapeCompositeStep = new CompositeStep("Escape", EscapeSubSteps);
            EscapeCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            #region FourthMeasureCompositeStep
              var FourthCompositeStep = BuildMeasureCompositeStep("4th Measure");
            #endregion

            #region UnLoadingCompositeStep
            var UnLoadingSubSteps = new List<StepBase>();
            if (!IsHandwareDemoPlatForm)
            {
                UnLoadingSubSteps.Add(new FuncStep("VacuumStop", async ct => await VacuumStopAsync(ct)));
            }
               
            UnLoadingSubSteps.Add(new FuncStep("UnLoadInit", async ct => await UnLoadInitAsync(ct)));
            UnLoadingSubSteps.Add(new FuncStep("等待信号", async ct => await WaitSignal(ct)));
            var UnLoadingCompositeStep = new CompositeStep("UnLoading", UnLoadingSubSteps);
            UnLoadingCompositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };
            #endregion

            var stepsList = new List<(string, Func<CancellationToken, Task<StepResult>>)>();

            stepsList.Add(("Loading", async ct => await LoadingCompositeStep.RunAsync(ct)));
            stepsList.Add(("1st Measure", async ct => await FirstMeasureCompositeStep.RunAsync(ct)));
            if (UsingRecipeParameter.AutoDress1stGrindUse)
            {
                stepsList.Add(("1st Dress", async ct => await DressCompositeStep.RunAsync(ct)));
            }
            stepsList.Add(("Origin", async ct => await OriginCompositeStep.RunAsync(ct)));
            stepsList.Add(("Rapid", async ct => await RapidCompositeStep.RunAsync(ct)));
            stepsList.Add(("Safety", async ct => await SafetyCompositeStep.RunAsync(ct)));
            stepsList.Add(("1st Grind", async ct => await FirstGrindCompositeStep.RunAsync(ct)));
            stepsList.Add(("1st SparkOut", async ct => await FirstSparkOutCompositeStep.RunAsync(ct)));
            stepsList.Add(("2nd Measure", async ct => await SecondCompositeStep.RunAsync(ct)));
 
            if (UsingRecipeParameter.AutoDress2ndGrindUse)
            {
                stepsList.Add(("2nd Dress", async ct => await DressCompositeStep.RunAsync(ct)));
            }

            stepsList.Add(("2nd Grind", async ct => await SecondGrindCompositeStep.RunAsync(ct)));
            stepsList.Add(("2nd SparkOut", async ct => await SecondSparkOutCompositeStep.RunAsync(ct)));
            stepsList.Add(("3rd Measure", async ct => await ThirdCompositeStep.RunAsync(ct)));

            if (UsingRecipeParameter.AutoDress3rdGrindUse)
            {
                stepsList.Add(("3rd Dress", async ct => await DressCompositeStep.RunAsync(ct)));
            }
            stepsList.Add(("3rd Grind", async ct => await ThirdGrindCompositeStep.RunAsync(ct)));
            stepsList.Add(("3rd SparkOut", async ct => await ThirdSparkOutCompositeStep.RunAsync(ct)));
            stepsList.Add(("Escape", async ct => await EscapeCompositeStep.RunAsync(ct)));
            stepsList.Add(("4th Measure", async ct => await FourthCompositeStep.RunAsync(ct)));
            stepsList.Add(("UnLoading", async ct => await UnLoadingCompositeStep.RunAsync(ct)));

            var chainSteps = stepsList.ToArray();
            return _chainFactory.CreateChain(chainSteps);
        }

       
        private CompositeStep BuildMeasureCompositeStep(string stepName, bool registerFaultHandler = false)
        {
            var compositeStep = new CompositeStep(stepName, CreateOMMSubSteps());

            compositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = subStep.Name);
            };

            if (registerFaultHandler)
            {
                var faultHandler = new FuncStep("故障处理_信号超时", async ct =>
                {
                    Logs.LogInfo("进入故障处理步：处理信号超时");
                    await Task.Delay(1, ct);
                    return StepResult.Success;
                });
                compositeStep.RegisterFaultHandler("故障处理", faultHandler);
            }

            return compositeStep;
        }

        private void RebuildCarChain()
        {
          
            if (CarChain != null)
            {
                CarChain.StepStarted -= OnStepStarted;
                CarChain.StepFinished -= OnStepFinished;
            }

        
            var newChain = BuildCarChain();

         
            newChain.StepStarted += OnStepStarted;
            newChain.StepFinished += OnStepFinished;
            newChain.StateObservable.Subscribe(OnChainStateChanged).DisposeWith(_disposables);
            newChain.StateObservable
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(async state =>
                {
                    if (state == ChainState.Running) StartTimer();
                    else if (state == ChainState.Completed || state == ChainState.Error || state == ChainState.Idle) StopTimer();

               
                    if (state == ChainState.Completed && CurrentGlobalMode == GlobalMode.Auto && IsCyclic )
                    {
                        _isRestarting = true;
                        Logs.LogInfo("自动流程完成，准备循环重启...");
                        try
                        {
                            _isRestarting = true;
                            await StopAllAndResetAsync();
                            await CarChain.StartAsync();
                        }
                        finally
                        {
                            _isRestarting = false;
                        }
                    }
                })
                .DisposeWith(_disposables);
            newChain.StepStarted += step =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = step.Name);
            };

            CarChain = newChain;
        }

        private void OnStepStarted(StepBase step)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                CurrentCompositeStepName = step.Name;
                CurrentSubStepName = "";
            });
        }

        private void OnStepFinished(StepBase step, StepResult result)
        {
            Logs.LogInfo($"步进链步骤完成：{step.Name}，结果：{result}");
        }

        private void OnChainStateChanged(ChainState state)
        {
            Logs.LogInfo($"步进链状态变更为：{state}");
        }


        #region 构造函数
        public OperationViewModel(IControlCard controlCard,
                              IWorkflowService workflow,
                              IChainFactory chainFactory,
                              ISystemConfigManager systemConfigManager,
                              IRecipeService recipeService,
                              ICylinderManager cylinderManager,
                              IInventerService inventerService,
                              IVirtualKeyboardService keyboardService,
                              IAlarmService alarmService,
                              IHandwheelService handwheelService,
                              IProbeService probeService,
                              OperationDevice operationDevice,
                              IEventAggregator eventAggregator,
                              IDialogService dialogService)
        {
            ControlCard = controlCard;
            CylinderManager = cylinderManager;
            SystemConfigManager = systemConfigManager;
            _recipeService = recipeService;
            InventerService = inventerService;
            _probeService = probeService;
            _operationDevice = operationDevice;
            _dialogService = dialogService;
            _operationDevice.WheelWearLimitExceeded += OnWheelWearLimitExceeded;
            _operationDevice.FsmChainFailed += OnFsmChainFailed;
            _operationDevice.MeasureAllocationChanged += OnMeasureAllocationChanged;
            _workflow = workflow;
            _chainFactory = chainFactory;
            KeyboardService = keyboardService;
            _alarmService = alarmService;
            EventAggregator = eventAggregator;
            _handwheelService = handwheelService;
            ControlCard.leadscrew_comp(true);
            EventAggregator.GetEvent<MachineIOViewStateEvent>()
                .Subscribe(OnMachineIOViewStateChanged, ThreadOption.UIThread, false);

            EventAggregator.GetEvent<ProbeActionRequestEvent>()
           .Subscribe(async direction =>
           {
             
               Logs.LogInfo($"OperationViewModel: ✅ 收到探针动作事件! direction={direction}");
               await ExecuteProbeActionAsync(direction, CancellationToken.None);
           }).DisposeWith(_disposables);

             EventAggregator.GetEvent<ExecuteMeasureStepEvent>()
              .Subscribe(async (stepName) =>
              {
                  Logs.LogInfo($"OMM界面执行一键测量步骤");

                  if (CarChain == null || CarChain.State != ChainState.Idle)
                  {
                      Logs.LogError("链条未就绪");
                      return;
                  }

                  // 构建并执行
                  var step = BuildMeasureCompositeStep(stepName);
                  var result = await step.RunAsync(CancellationToken.None);

                  Logs.LogInfo($"测量步骤 {stepName} 执行完成，结果: {result}");
              })
              .DisposeWith(_disposables);


            EventAggregator
            .GetEvent<DressCompositeStepRequestEvent>()
            .Subscribe(OnDressCompositeRequest)
            .DisposeWith(_disposables);



            ShowKeyboardCommand = ReactiveCommand.Create<TextBox>(tb => KeyboardService.Show(tb));

            InventerService.TorqueAccidentExceeded += OnTorqueAccidentExceeded;
            InventerService.TorqueAccidentThreshold = 50.0; // 根据需要设置阈值，单位%
            ApplyHardwarePlatformSettings();
       
            this.WhenAnyValue(x => x._recipeService.UsingRecipe.Parameters.AutoDress1stGrindUse,
                              x => x._recipeService.UsingRecipe.Parameters.AutoDress2ndGrindUse,
                              x => x._recipeService.UsingRecipe.Parameters.AutoDress3rdGrindUse)
                .Skip(1)
                .Subscribe(_ => RebuildCarChain())
                .DisposeWith(_disposables);

            this.WhenAnyValue(x => x._recipeService.UsingRecipe.Parameters)
                .Subscribe(_ => this.RaisePropertyChanged(nameof(UsingRecipeParameter)))
                .DisposeWith(_disposables);

            this.WhenAnyValue(x => x.CurrentSubStepName)
                .Subscribe(name =>
                {
                    CompositeStepMessage = name; 
                    EventAggregator.GetEvent<CompositeStepMessageChangedEvent>().Publish(name);
                })
                .DisposeWith(_disposables);

            this.WhenAnyValue(
                     x => x.ControlCard.ServoDatas[0].ActualPosition,
                     x => x.ThirdGrindWheelPos)
                 .Subscribe(tuple =>
                 {
                     var (displayPos, thirdPos) = tuple;
                     EscapeDisplay = thirdPos - displayPos;
                 })
                 .DisposeWith(_disposables);

            this.WhenAnyValue(x => x._handwheelService.IsRunning)
           .Subscribe(async isRunning =>
           {
               try
               {
                   var ct = CancellationToken.None; 

                   if (isRunning)
                   {
                       await CylinderManager.GetCylinder(CylinderType.HandwheelLight)
                           .ExtendAsync(ct);
                       Logs.LogInfo("手轮指示灯已开启");
                   }
                   else
                   {
                       await CylinderManager.GetCylinder(CylinderType.HandwheelLight)
                           .RetractAsync(ct);
                       Logs.LogInfo("手轮指示灯已关闭");
                   }
               }
               catch (Exception ex)
               {
                   Logs.LogError($"手轮指示灯控制异常: {ex.Message}");
               }
           })
           .DisposeWith(_disposables);

          


            ControlCard.EmergencyStopTriggered += OnEmergencyStopTriggered;  

            ControlCard.StartButtonPressed += OnStartButtonPressed;

            ControlCard.StopButtonPressed += OnStopButtonPressed;

            // 实体面板：停在 MachineIO 时忽略，避免与 IO 页点位相冲突
            ControlCard.PanelVacuum1SuctionButtonPressed += () => OnHardwarePanelVacuumSuction(1);
            ControlCard.PanelVacuum2SuctionButtonPressed += () => OnHardwarePanelVacuumSuction(2);
            ControlCard.PanelVacuum3SuctionButtonPressed += () => OnHardwarePanelVacuumSuction(3);

            ControlCard.PanelVacuum1BreakButtonPressed += () => OnHardwarePanelVacuumBreak(1);
            ControlCard.PanelVacuum2BreakButtonPressed += () => OnHardwarePanelVacuumBreak(2);
            ControlCard.PanelVacuum3BreakButtonPressed += () => OnHardwarePanelVacuumBreak(3);

            ControlCard.PanelDoorOpenButton_OPENButtonPressed += ()=>OnPanelDoorOpenButton_OPENButtonPressed();
            ControlCard.PanelDoorCloseButton_CLOSEButtonPressed += () => OnPanelDoorCloseButton_CLOSEButtonPressed();

            ControlCard.SafetyDoorFullyClosedChanged += OnSafetyDoorStateChanged;

            ControlCard.VacuumPumpAlarmChanged += OnVacuumAlarmChanged;

            // Manual / MachineIO 一键：不因 _isInMachineIOView 屏蔽
            VacuumStartSubscription = EventAggregator.GetEvent<VacuumStartRequestEvent>()
           .Subscribe(OnPanelVacuumSuctionButtonPressed);

            VacuumBreakSubscription = EventAggregator.GetEvent<VacuumBreakRequestEvent>()
                .Subscribe(OnPanelVacuumBreakButtonPressed);

            _dressCoolantStartSubscription = EventAggregator.GetEvent<DressCoolantStartRequestEvent>()
           .Subscribe(OnDressCoolantStartRequest);
            _dressCoolantStopSubscription = EventAggregator.GetEvent<DressCoolantStopRequestEvent>()
                .Subscribe(OnDressCoolantStopRequest);

            _ClearWaterStartSubscription = EventAggregator.GetEvent<ClearWaterStartRequestEvent>()
              .Subscribe(OnClearWaterStartRequest);
            _ClearWaterStopSubscription = EventAggregator.GetEvent<ClearWaterStopRequestEvent>()
                .Subscribe(OnClearWaterStopRequest);

            _CoolantStartSubscription = EventAggregator.GetEvent<CoolantStartRequestEvent>()
               .Subscribe(OnCoolantStartRequest);
            _CoolantStopSubscription = EventAggregator.GetEvent<CoolantStopRequestEvent>()
                .Subscribe(OnCoolantStopRequest);

            _AirDamperStartSubscription = EventAggregator.GetEvent<AirDamperStartRequestEvent>()
                 .Subscribe(OnAirDamperStartRequest);
            _AirDamperStopSubscription = EventAggregator.GetEvent<AirDamperStopRequestEvent>()
                .Subscribe(OnAirDamperStopRequest);


            Observable.Interval(TimeSpan.FromMilliseconds(500))
                .Subscribe(_ => DressRpm = (int)(ControlCard.ServoDatas[(ushort)AxisType.Dress].ActualVelocity*0.125))
                .DisposeWith(_disposables);
            Observable.Interval(TimeSpan.FromMilliseconds(500))
                .Subscribe(_ => Load = Math.Round(new Random().NextDouble(), 2))
                .DisposeWith(_disposables);
            Observable.Interval(TimeSpan.FromMilliseconds(500))
                .Subscribe(_ => TableRpm = (int)(ControlCard.ServoDatas[(ushort)AxisType.Table].ActualVelocity))
                .DisposeWith(_disposables);
            Observable.Interval(TimeSpan.FromMilliseconds(500))
                .Subscribe(_ => WheelRpm = InventerService.CurrentRPM)
                .DisposeWith(_disposables);

           
            AvgList.CollectionChanged += (s, e) =>
            {
                FirstValue = AvgList.Count > 0 ? AvgList[0] : 0;
                SecondValue = AvgList.Count > 1 ? AvgList[1] : 0;
                ThirdValue = AvgList.Count > 2 ? AvgList[2] : 0;
            };
            FirstValue = AvgList.Count > 0 ? AvgList[0] : 0;
            SecondValue = AvgList.Count > 1 ? AvgList[1] : 0;
            ThirdValue = AvgList.Count > 2 ? AvgList[2] : 0;

            DressTouchPos = systemConfigManager.SoftwareConfig.DressTouchPosition;

            _workflow.GlobalModeController.WhenAnyValue(x => x.CurrentMode)
                .Subscribe(mode =>
                {
                    RxApp.MainThreadScheduler.Schedule(async () =>
                    {
                        CurrentGlobalMode = mode;
                        UpdateButtonText(mode);
                        UpdateCanPause();
                         await  UpdateThreeColorLights(mode);
                    });
                })
                .DisposeWith(_disposables);

            this.WhenAnyValue(x => x.IsAutoRunning)
                .Subscribe(_ => UpdateCanPause())
                .DisposeWith(_disposables);

            ButtonCommand = ReactiveCommand.Create(ExecuteAsync);

            var canPause = this.WhenAnyValue(x => x.CanPause);
            PauseCommand = ReactiveCommand.CreateFromTask(ToggleFsmPauseAsync, canPause);

            OpenFsmPreallocationDialogCommand = ReactiveCommand.Create(() =>
            {
                _dialogService.ShowDialog("FsmPreallocationDialogView", new DialogParameters(), _ => { });
            });

            OpenOperationFsmRunDialogCommand = ReactiveCommand.Create(
                () => _dialogService.ShowDialog(Core.Models.Names.OperationFsmRunView, new DialogParameters(), _ => { }),
                this.WhenAnyValue(x => x.UseOperationFsm));

            OpenFsmStatusWindowCommand = ReactiveCommand.Create(OpenFsmStatusWindow);

            this.WhenAnyValue(
                    x => x.CurrentGlobalMode,
                    x => x.IsAutoRunning,
                    x => x.UseOperationFsm,
                    (_, __, ___) => 0)
                .Subscribe(_ =>
                {
                    this.RaisePropertyChanged(nameof(CanStartFsm));
                    this.RaisePropertyChanged(nameof(CanStopFsm));
                    this.RaisePropertyChanged(nameof(ShowLegacyFsmStartControls));
                })
                .DisposeWith(_disposables);

            DressOnlyTrialCommand = ReactiveCommand.CreateFromTask(DressOnlyTrialAsync);

            // 初始构建链条
            CarChain = BuildCarChain();
            CarChain.StepStarted += OnStepStarted;
            CarChain.StepFinished += OnStepFinished;
            CarChain.StateObservable.Subscribe(OnChainStateChanged).DisposeWith(_disposables);
            _ = EnsureBaselineRecipeLoadedAsync();
            CarChain.StateObservable
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(async state =>
                {
                    if (state == ChainState.Running) StartTimer();
                    else if (state == ChainState.Completed || state == ChainState.Error || state == ChainState.Idle) StopTimer();

                    if (state == ChainState.Completed && CurrentGlobalMode == GlobalMode.Auto && IsCyclic && !_isRestarting)
                    {
                        _isRestarting = true;
                        Logs.LogInfo("自动流程完成，准备循环重启...");

                        await ResetHardwareStateAsync();

                        lock (_clearLock)
                        {
                            _isInitialCleared = false;
                            AvgList.Clear();
                            _allDataList.Clear();
                            _batchList.Clear();
                        }
                        AverageOf18 = 0;
                        CurrentRound = 1;
                        MaxThick = 0;
                        TargetThick = 0;
                        WorkAmount = 0;
                        TimerText = "00:00:00";
                        _stopwatch.Reset();
                        _timerSubscription?.Dispose();
                        _timerSubscription = null;

                        CarChain.Reset();
                        await CarChain.StartAsync();

                        _isRestarting = false;
                    }
                })
                .DisposeWith(_disposables);

        
            this.WhenAnyValue(x => x.CarChain)
                .Where(chain => chain != null)
                .Subscribe(chain =>
                {
                    
                    chain.StateObservable
                        .ObserveOn(RxApp.MainThreadScheduler)
                        .Subscribe(state =>
                        {
                            if (state == ChainState.Running)
                            {
                                _currentRunStartTime = DateTime.Now;
                            }
                            else if (state == ChainState.Completed || state == ChainState.Error || state == ChainState.Idle)
                            {
                                if (_currentRunStartTime.HasValue)
                                {
                                    _accumulatedSeconds += (DateTime.Now - _currentRunStartTime.Value).TotalSeconds;
                                    _currentRunStartTime = null;
                                }
                            }
                          
                            if (state == ChainState.Idle)
                            {
                                _idleStartTime = DateTime.Now;
                            }
                            else if (state != ChainState.Idle && _idleStartTime.HasValue)
                            {
                                _accumulatedIdleSeconds += (DateTime.Now - _idleStartTime.Value).TotalSeconds;
                                _idleStartTime = null;
                            }
                        })
                        .DisposeWith(_disposables);
                })
                .DisposeWith(_disposables);

         
            _totalRunTimeDisplay = Observable.Interval(TimeSpan.FromSeconds(1))
                .Select(_ =>
                {
                    double total = _accumulatedSeconds;
                    if (_currentRunStartTime.HasValue)
                        total += (DateTime.Now - _currentRunStartTime.Value).TotalSeconds;
                    return TimeSpan.FromSeconds(total).ToString(@"hh\:mm\:ss");
                })
                .ObserveOn(RxApp.MainThreadScheduler)
                .ToProperty(this, x => x.TotalRunTimeDisplay)
                .DisposeWith(_disposables);

            // 空闲时间显示
            _totalIdleTimeDisplay = Observable.Interval(TimeSpan.FromSeconds(1))
                .Select(_ =>
                {
                    double total = _accumulatedIdleSeconds;
                    if (_idleStartTime.HasValue)
                        total += (DateTime.Now - _idleStartTime.Value).TotalSeconds;
                    return TimeSpan.FromSeconds(total).ToString(@"hh\:mm\:ss");
                })
                .ObserveOn(RxApp.MainThreadScheduler)
                .ToProperty(this, x => x.TotalIdleTimeDisplay)
                .DisposeWith(_disposables);


            CarChain.StepStarted += step =>
            {
                RxApp.MainThreadScheduler.Schedule(() => CurrentSubStepName = step.Name);
            };
        }
        #endregion

        #region LoadingPart
            private async Task<StepResult> LoadInitAsync(CancellationToken ct)
            {
                try
                {
                    await InventerService.FreeStopAsync(true);

                    await ControlCard.MoveToZeroAsync(AxisType.Table, ct);

                    if (!IsHandwareDemoPlatForm)
                    {
                        var loadPos = SystemConfigManager.OperationConfig.HandlerLoadingPositionDeg;
                        if (Math.Abs(loadPos) > 0.001)
                        {
                            if (!await EnsureHandlerTransferSafeAsync(ct))
                                return StepResult.Failure;
                            if (!await MoveTableToPositionAsync(loadPos, ct, "上料位"))
                                return StepResult.Failure;
                            await CylinderManager.GetCylinder(CylinderType.VacuumHandler_Sol).ExtendAsync(ct);
                        }
                    }

                    double newSpeed = UsingRecipeParameter?.RapidMoveSpeed ?? 1000;
                    ControlCard.SetSpeed(AxisType.Wheel, newSpeed * 1000);
                    double pos = SystemConfigManager.WheelAxisParams.等待位;
                    await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, pos,ct);

                    newSpeed  =  SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Dress]?.RunSpeed ?? 0;
                    ControlCard.SetSpeed(AxisType.Dress, newSpeed );
                    pos = SystemConfigManager.DressAxisParams.等待位;
                    await ControlCard.MoveAbsoluteAsync(AxisType.Dress, pos, ct);


                    newSpeed = SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.OMM]?.RunSpeed ?? 0;
                    ControlCard.SetSpeed(AxisType.OMM, newSpeed);
                    pos = SystemConfigManager.OMMAxisParams.等待位;
                    await ControlCard.MoveAbsoluteAsync(AxisType.OMM, pos, ct);

                    await ResetHardwareStateAsync();

                   


                return StepResult.Success;

                }
                catch (OperationCanceledException)
                {
                    Logs.LogInfo("主轴转动操作被取消");
                    return StepResult.Failure;
                }
                catch (Exception ex)
                {
                    Logs.LogError($"主轴转动失败: {ex.Message}");
                    return StepResult.Failure;
                }
            }

        private async Task<bool> WaitForConditionAsync(
                                Func<bool> condition,
                                int timeoutMs,
                                string timeoutErrorMsg,
                                CancellationToken ct)
        {
            int elapsed = 0;
            const int checkInterval = 200;

            while (elapsed < timeoutMs && !condition())
            {
                try
                {
                    await Task.Delay(checkInterval, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    Logs.LogInfo("等待条件被取消");
                    return false;
                }
                elapsed += checkInterval;
            }

            if (!condition())
            {
                Logs.LogError(timeoutErrorMsg);
                return false;
            }
            return true;
        }


        /// <summary>启泵诊断快照：启停 OUT / 运行 DI / 报警 / 泵水阀（反逻辑注明 true=停）。</summary>
        private void LogVacuumPumpDiag(
            string phase,
            int pumpIndex,
            DI overloadDi,
            DI coolingDi,
            DI tempDi,
            DI leakDi,
            DI runningDi,
            DO startStopDo)
        {
            var io = ControlCard.IOEntity;
            var outStop = io.OUTCollection[(int)startStopDo].Value;
            var runStop = io[runningDi].Value;
            var waterOpen = !io.OUTCollection[(int)DO.VacuumPumpWaterValve].Value;
            Logs.LogInfo(
                $"[真空诊断] {phase} 泵{pumpIndex} " +
                $"启停OUT={(outStop ? "停(true)" : "运行(false)")} " +
                $"运行DI={(runStop ? "停(true)" : "运行(false)")} " +
                $"过载={(io[overloadDi].Value ? "OK" : "报警")} " +
                $"泵冷水DI={(io[coolingDi].Value ? "OK" : "报警")} " +
                $"温异={(io[tempDi].Value ? "OK" : "报警")} " +
                $"漏水={(io[leakDi].Value ? "OK" : "报警")} " +
                $"泵水阀Y16={(waterOpen ? "开" : "关")}");
        }

        private static DO GetVacuumPumpStartStopDo(int pumpIndex)
        {
            switch (pumpIndex)
            {
                case 1: return DO.VacuumPump1StartStop;
                case 2: return DO.VacuumPump2StartStop;
                case 3: return DO.VacuumPump3StartStop;
                default: throw new ArgumentOutOfRangeException(nameof(pumpIndex));
            }
        }

        private async Task<bool> StartVacuumPumpAsync(CancellationToken ct, int pumpIndex = 1)
        {
            DI OverLoadalarmDi, CoolingwaterFlowDi, tempAbnormalDi, waterLeakDi, runningStatusDi;
            CylinderType startStopCylinder;

            switch (pumpIndex)
            {
                case 1:
                    OverLoadalarmDi = DI.VacuumPump1OverLoadAlarm;
                    CoolingwaterFlowDi = DI.PumpCoolingWaterDetection;
                    tempAbnormalDi = DI.VacuumPumpTemperatureAbnormalAlarm;
                    waterLeakDi = DI.VacuumPumpWaterLeakAlarm;
                    runningStatusDi = DI.VacuumPump1RunningStatus;
                    startStopCylinder = CylinderType.VacuumPump1StartStop;
                    break;
                case 2:
                    OverLoadalarmDi = DI.VacuumPump2OverLoadAlarm;
                    CoolingwaterFlowDi = DI.PumpCoolingWaterDetection;
                    tempAbnormalDi = DI.VacuumPumpTemperatureAbnormalAlarm;
                    waterLeakDi = DI.VacuumPumpWaterLeakAlarm;
                    runningStatusDi = DI.VacuumPump2RunningStatus;
                    startStopCylinder = CylinderType.VacuumPump2StartStop;
                    break;
                case 3:
                    OverLoadalarmDi = DI.VacuumPump3OverLoadAlarm;
                    CoolingwaterFlowDi = DI.PumpCoolingWaterDetection;
                    tempAbnormalDi = DI.VacuumPumpTemperatureAbnormalAlarm;
                    waterLeakDi = DI.VacuumPumpWaterLeakAlarm;
                    runningStatusDi = DI.VacuumPump3RunningStatus;
                    startStopCylinder = CylinderType.VacuumPump3StartStop;
                    break;
                default:
                    Logs.LogError($"无效的真空泵索引: {pumpIndex}");
                    return false;
            }

            var startStopDo = GetVacuumPumpStartStopDo(pumpIndex);
            LogVacuumPumpDiag("启泵前", pumpIndex, OverLoadalarmDi, CoolingwaterFlowDi, tempAbnormalDi, waterLeakDi, runningStatusDi, startStopDo);

            // 检查报警
            if (!ControlCard.IOEntity[OverLoadalarmDi].Value ||
                !ControlCard.IOEntity[CoolingwaterFlowDi].Value ||
                !ControlCard.IOEntity[tempAbnormalDi].Value ||
                !ControlCard.IOEntity[waterLeakDi].Value)
            {
                Logs.LogError(
                    $"[真空诊断] 泵{pumpIndex}报警门禁失败 " +
                    $"过载Raw={ControlCard.IOEntity[OverLoadalarmDi].Value} " +
                    $"泵冷水Raw={ControlCard.IOEntity[CoolingwaterFlowDi].Value} " +
                    $"温异Raw={ControlCard.IOEntity[tempAbnormalDi].Value} " +
                    $"漏水Raw={ControlCard.IOEntity[waterLeakDi].Value}");
                Logs.LogError($"真空泵{pumpIndex}存在报警，无法启动");
                return false;
            }

            if (ControlCard.IOEntity[runningStatusDi].Value)
            {
                Logs.LogInfo($"[真空诊断] 泵{pumpIndex}判定未运行(运行DI=true)，发启泵命令(Extend)，尚未开主控阀");
                Logs.LogInfo($"真空泵{pumpIndex}未运行，准备启动...");
                var pump = CylinderManager.GetCylinder(startStopCylinder);
                Logs.LogInfo($"[真空诊断] 泵{pumpIndex}气缸IsExtended={pump.Status.IsExtended}，先Pulse(Retract→Extend)");
                await pump.RetractAsync(ct);
                await pump.ExtendAsync(ct);
                LogVacuumPumpDiag("启泵命令已发", pumpIndex, OverLoadalarmDi, CoolingwaterFlowDi, tempAbnormalDi, waterLeakDi, runningStatusDi, startStopDo);

                // 等运行反馈：每 5s 打一次快照，避免空等无 log
                const int timeoutMs = 30000;
                const int checkInterval = 200;
                const int snapshotEveryMs = 5000;
                int elapsed = 0;
                int nextSnapshot = snapshotEveryMs;
                while (elapsed < timeoutMs && ControlCard.IOEntity[runningStatusDi].Value)
                {
                    try
                    {
                        await Task.Delay(checkInterval, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        Logs.LogInfo($"[真空诊断] 泵{pumpIndex}等待运行反馈被取消 elapsed={elapsed}ms");
                        return false;
                    }
                    elapsed += checkInterval;
                    if (elapsed >= nextSnapshot)
                    {
                        LogVacuumPumpDiag($"等待运行反馈{elapsed}ms", pumpIndex, OverLoadalarmDi, CoolingwaterFlowDi, tempAbnormalDi, waterLeakDi, runningStatusDi, startStopDo);
                        nextSnapshot += snapshotEveryMs;
                    }
                }

                if (ControlCard.IOEntity[runningStatusDi].Value)
                {
                    LogVacuumPumpDiag("启泵超时(运行DI仍为停)", pumpIndex, OverLoadalarmDi, CoolingwaterFlowDi, tempAbnormalDi, waterLeakDi, runningStatusDi, startStopDo);
                    Logs.LogError($"真空泵{pumpIndex}启动超时，未在规定时间内运行");
                    Logs.LogError($"真空泵{pumpIndex}启动失败");
                    return false;
                }

                LogVacuumPumpDiag("启泵成功(运行DI=运行)", pumpIndex, OverLoadalarmDi, CoolingwaterFlowDi, tempAbnormalDi, waterLeakDi, runningStatusDi, startStopDo);
                Logs.LogInfo($"真空泵{pumpIndex}已成功启动");
            }
            else
            {
                LogVacuumPumpDiag("已在运行跳过启令", pumpIndex, OverLoadalarmDi, CoolingwaterFlowDi, tempAbnormalDi, waterLeakDi, runningStatusDi, startStopDo);
                Logs.LogInfo($"真空泵{pumpIndex}已在运行状态");
            }
            return true;
        }

        private async Task<bool> StopVacuumPumpAsync(CancellationToken ct, int pumpIndex = 1)
        {
            
            DI runningStatusDi;
            CylinderType startStopCylinder;

            switch (pumpIndex)
            {
                case 1:
                   
                    runningStatusDi = DI.VacuumPump1RunningStatus;
                    startStopCylinder = CylinderType.VacuumPump1StartStop;
                    break;
                case 2:
                    
                    runningStatusDi = DI.VacuumPump2RunningStatus; 
                    startStopCylinder = CylinderType.VacuumPump2StartStop;
                    break;
                case 3:
                   
                    runningStatusDi = DI.VacuumPump3RunningStatus; 
                    startStopCylinder = CylinderType.VacuumPump3StartStop;
                    break;
                default:
                    Logs.LogError($"无效的真空泵索引: {pumpIndex}");
                    return false;
            }

            
          
            if (!ControlCard.IOEntity[runningStatusDi].Value)
            {
                Logs.LogInfo($"真空泵{pumpIndex}运行 中，准备关闭...");
                await CylinderManager.GetCylinder(startStopCylinder).RetractAsync(ct);

                bool started = await WaitForConditionAsync(
                    () => ControlCard.IOEntity[runningStatusDi].Value,
                    30000,
                    $"真空泵{pumpIndex}关闭超时，未在规定时间内运行",
                    ct);
                if (!started)
                {
                    Logs.LogError($"真空泵{pumpIndex}关闭失败");
                    return false;
                }
                Logs.LogInfo($"真空泵{pumpIndex}已成功关闭");
            }
            else
            {
                Logs.LogInfo($"真空泵{pumpIndex}已在关闭状态");
            }
            return true;
        }


        private async Task<StepResult> VacuumStartAsync(CancellationToken ct)
        {
            try
            {
               
                var tasks = vacuumStartChannels.Select(channel => BuildVacuumChannelAsync(channel, ct)).ToArray();

                bool[] results = await Task.WhenAll(tasks);
                if (results.All(r => r))
                {
                    Logs.LogInfo("所有真空压力已建立，真空启动完成");
                    return StepResult.Success;
                }
                else
                {
                    Logs.LogError("部分或全部真空通道建立失败");
                    return StepResult.Failure;
                }
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("真空启动操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"真空启动失败: {ex.Message}");
                return StepResult.Failure;
            }
        }


        #endregion

        #region OMMPart
        private List<StepBase> CreateOMMSubSteps()
        {
            var steps = new List<StepBase>();
            steps.Add(new FuncStep("测高气缸开门", async ct => await OMMCylinderOpenDoor(ct)));
            steps.Add(new FuncStep("测高轴到开阀测量位", async ct => await OMMMoveToDetectPos(ct)));

            var angles = new[] { "壹号正角度", "壹号负角度", "贰号正角度", "贰号负角度", "叁号正角度", "叁号负角度" };
            foreach (var angle in angles)
            {
                steps.Add(new FuncStep($"转台到{angle}", async ct => await TableTurnToAngle(angle, ct)));
                steps.Add(new FuncStep($"探头开阀({angle})", async ct => await OMMOpenValves(ct)));
                steps.Add(new FuncStep($"探头关阀({angle})", async ct => await OMMCloseValves(ct)));
            }
            steps.Add(new FuncStep("测高数据处理", async ct => await OMMDataDeal(ct)));
            steps.Add(new FuncStep("测高轴回等待位", async ct => await OMMBack(ct)));
            steps.Add(new FuncStep("测高气缸关门", async ct => await OMMCylinderCloseDoor(ct)));
            return steps;
        }

     
        private async Task<StepResult> OMMCylinderOpenDoor(CancellationToken ct)
        {
            try
            {
                Logs.LogInfo("OMMCylinderOpenDoor 开始执行");

                await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).RetractAsync(ct);

                if(!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                     () => !ControlCard.IOEntity[DI.GeneralCleaningWaterDetection].Value,
                     30000,
                     "整机主控阀关闭超时，在规定时间内水流量信号还是存在",
                     ct);
                    if (!started)
                    {
                        Logs.LogError($"整机主控阀关闭失败");
                        return StepResult.Failure;
                    }
                }
               

                if (IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Yellow,Level.Open);
                }
                else
                {
                    var cylinder = CylinderManager.GetCylinder(CylinderType.OMMDoor);
                    Logs.LogInfo($"气缸开门前状态: IsExtended={cylinder.Status.IsExtended}, IsRetracted={cylinder.Status.IsRetracted}, IsBusy={cylinder.Status.IsBusy}, IsFaulted={cylinder.Status.IsFaulted}");

                    await cylinder.ExtendAsync(ct);

                    Logs.LogInfo($"气缸开门后状态: IsExtended={cylinder.Status.IsExtended}, IsRetracted={cylinder.Status.IsRetracted}, IsBusy={cylinder.Status.IsBusy}, IsFaulted={cylinder.Status.IsFaulted}");
                }
             
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("OMM气缸开门操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"OMM气缸开门失败: {ex.Message}");
             
                var cylinder = CylinderManager.GetCylinder(CylinderType.OMMDoor);
                Logs.LogError($"气缸故障原因: {cylinder.Status.FaultReason}, 状态消息: {cylinder.Status.StatusMessage}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> OMMMoveToDetectPos(CancellationToken ct)
        {
            bool speedChanged = false;
            double originalSpeed = 0;
         
            try
            {
                if (CurrentRound != 1)
                {
                    bool gotSpeed = ControlCard.GetSpeed(AxisType.Wheel, ref originalSpeed);
                    if (!gotSpeed)
                    {
                        Logs.LogError("获取 Wheel 轴预设速度失败，将使用0作为原始速度");
                        originalSpeed = 0;
                    }
                    double newSpeed = UsingRecipeParameter?.RapidMoveSpeed ?? 1000;
                    ControlCard.SetSpeed(AxisType.Wheel, newSpeed * 250);
                    speedChanged = true;
                     
                    BeforeOMMWheelCurentPos = ControlCard.GetActualPosition((ushort)AxisType.Wheel);
                    Logs.LogInfo($"BeforeOMMWheelCurentPos :{BeforeOMMWheelCurentPos}");
                    double dis = SystemConfigManager.WheelAxisParams.OMMPos;
                    await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, dis, ct);
                }
                if (IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Red, Level.Open);
                }
                else
                {
                    await CylinderManager.GetCylinder(CylinderType.HeightMeasurementDustRemoval_Sol).ExtendAsync(ct);
                }
                  
                double pos = SystemConfigManager.OMMAxisParams.开阀测量位;
                await ControlCard.MoveAbsoluteAsync(AxisType.OMM, pos, ct);
               
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("OMMMoveToDetectPos 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"OMMMoveToDetectPos失败: {ex.Message}");
                return StepResult.Failure;
            }
            finally
            {
                if (speedChanged && originalSpeed != 0)
                {
                    ControlCard.SetSpeed(AxisType.Wheel, originalSpeed);
                }
            }
        }

        private static readonly Random _rand = new Random();

        private async Task<double> ReadProbeValueAsync(CancellationToken ct)
        {
            await Task.Delay(10, ct);

            if (IsHandwareDemoPlatForm)
            {
                double baseValue;
                switch (CurrentRound)
                {
                    case 1: baseValue = 915; break;
                    case 2: baseValue = 715; break;
                    case 3: baseValue = 615; break;
                    case 4: baseValue = 605; break;
                    default: baseValue = 900; break;
                }
                return baseValue + ((_rand.NextDouble() * 20) - 10);
            }

            if (!_probeService.IsInitialized)
            {
                Logs.LogWarning("[LegacyProbe] 探针服务未初始化，读数返回0");
                return 0;
            }

            var channels = new double[4];
            double maxValue = 0;
            int maxCh = -1;
            for (int i = 0; i < 4; i++)
            {
                channels[i] = _probeService.GetCurrentValue(i);
                if (channels[i] > maxValue)
                {
                    maxValue = channels[i];
                    maxCh = i;
                }
            }

            Logs.LogInfo(
                $"[LegacyProbe] 四通道 通道0={channels[0]:F2} 通道1={channels[1]:F2} " +
                $"通道2={channels[2]:F2} 通道3={channels[3]:F2} maxCh={maxCh} max={maxValue:F2}");

            if (maxValue <= 0)
                Logs.LogWarning("[LegacyProbe] 探针读数无效，当前最大值为0");

            return maxValue;
        }

        private void ProcessData(int round, List<double> batchData, bool isFinal)
        {
            double result;
            if (round == 1)
            {
                result = batchData.Max();
                Logs.LogInfo($"第{round}轮 - 批次最大值: {result:F2}");
            }
            else
            {
                result = Math.Round(batchData.Average(), 0, MidpointRounding.AwayFromZero);
                Logs.LogInfo($"第{round}轮 - 批次平均值(取整): {result:F0}");
            }
            if (isFinal)
            {
                AverageOf18 = result;
                MaxThick = result;
            }
            else
                AvgList.Add(result);
        }

        private async Task<StepResult> OMMOpenValves(CancellationToken ct)
        {
            try
            {
                Logs.LogInfo("OMMOpenValves: 开始下降探针");
                await ExecuteProbeActionAsync("Down", ct);
                Logs.LogInfo("OMMOpenValves: 探针下降完成");
                lock (_clearLock)
                {
                    if (!_isInitialCleared)
                    {
                        AvgList.Clear();
                        _allDataList.Clear();
                        _isInitialCleared = true;
                    }
                }
                var newData = new List<double>();
                for (int i = 0; i < 3; i++)
                {
                    double value = await ReadProbeValueAsync(ct);
                    newData.Add(value);
                    Logs.LogInfo($"[LegacyProbe] OMMOpenValves 第{i + 1}次读数={value:F2}（四通道取max）");
                }
                lock (_dataLock)
                {
                    _batchList.AddRange(newData);
                    _allDataList.AddRange(newData);
                    if (_batchList.Count >= 6)
                    {
                        var batchData = _batchList.Take(6).ToList();
                        ProcessData(CurrentRound, batchData, false);
                        _batchList.RemoveRange(0, 6);
                    }
                    if (_allDataList.Count >= 18)
                    {
                        var finalData = _allDataList.Take(18).ToList();
                        ProcessData(CurrentRound, finalData, true);
                        _isInitialCleared = false;
                    }
                }
                await Task.Delay(1000, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("OMMOpenValves 操作被取消");

                
                try
                {
                    await ExecuteProbeActionAsync("Up", CancellationToken.None);
                }
                catch { }

                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"OMMOpenValves失败: {ex.Message}");

                try
                {
                    await ExecuteProbeActionAsync("Up", CancellationToken.None);
                }
                catch { }

                return StepResult.Failure;
            }
        }

        private async Task<StepResult> OMMCloseValves(CancellationToken ct)
        {
            try
            {


                Logs.LogInfo("OMMCloseValves: 开始上升探针");
                await ExecuteProbeActionAsync("Up", ct);
                Logs.LogInfo("OMMCloseValves: 探针上升完成");
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("OMMCloseValves 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"OMMCloseValves失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> TableTurnToAngle(string angleName, CancellationToken ct)
        {
            try
            {
                double speed = UsingRecipeParameter?.FirstTableSpeed ?? 0;
                ControlCard.SetSpeed(AxisType.Table, speed);
                double angle = GetAnglePosition(angleName);
                await ControlCard.MoveAbsoluteAsync(AxisType.Table, angle, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("TableTurnToAngle 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"转台转到{angleName}失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private double GetAnglePosition(string angleName)
        {
            var param = SystemConfigManager.TableAxisParams;
            switch (angleName)
            {
                case "壹号正角度": return param.壹号正角度;
                case "壹号负角度": return param.壹号负角度;
                case "贰号正角度": return param.贰号正角度;
                case "贰号负角度": return param.贰号负角度;
                case "叁号正角度": return param.叁号正角度;
                case "叁号负角度": return param.叁号负角度;
                default: throw new ArgumentException($"未知角度名称: {angleName}");
            }
        }

        private async Task<StepResult> OMMCylinderCloseDoor(CancellationToken ct)
        {
            try
            {
                if (IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Yellow, Level.Close);
                }
                else
                {
                    await CylinderManager.GetCylinder(CylinderType.OMMDoor).RetractAsync(ct);
                   
                }
                if (CurrentRound == 2 || CurrentRound == 3)
                {
                    Logs.LogError($"OMMCylinderCloseDoor CurrentRound: {CurrentRound}");
              
                    double speed = UsingRecipeParameter?.RapidMoveSpeed ?? 1000;
                    ControlCard.SetSpeed(AxisType.Wheel, speed * 250);
                    double Pos = BeforeOMMWheelCurentPos - 100;
                    await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, Pos, ct);

                    double newSpeed = UsingRecipeParameter?.FirstSafetyGapSpeed ??10;
                    ControlCard.SetSpeed(AxisType.Wheel, newSpeed);

                    BeforeOMMWheelCurentPos -= UsingRecipeParameter?.AutoDressSafetyGap ?? 20;
                    await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, BeforeOMMWheelCurentPos, ct);
                }
                CurrentRound += 1;
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("OMMCylinderCloseDoor 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"OMM气缸关门失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> OMMBack(CancellationToken ct)
        {
            try
            {
                if (IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Red, Level.Close);
                }
                else
                {
                    await CylinderManager.GetCylinder(CylinderType.HeightMeasurementDustRemoval_Sol).RetractAsync(ct);
                }
                double dis = SystemConfigManager.OMMAxisParams.等待位;
                await ControlCard.MoveAbsoluteAsync(AxisType.OMM, dis, ct);
                await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).ExtendAsync(ct);              
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("OMMBack 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"OMMBack失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> OMMDataDeal(CancellationToken ct)
        {
            try
            {
                await Task.Delay(1, ct);
                UpdateHeightBenchmarks();
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("OMMDataDeal 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"OMMDataDeal失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private void UpdateHeightBenchmarks()
        {
            var param = UsingRecipeParameter;
            if (param == null)
            {
                FirstOMMBaseValue = SecondOMMBaseValue = ThirdOMMBaseValue = FourthOMMBaseValue = 0;
                return;
            }
            if (CurrentRound == 1)
            {
                var targetThick = MaxThick - param.TotalGrindAmount;
                FourthOMMBaseValue = targetThick;
                ThirdOMMBaseValue = FourthOMMBaseValue + param.ThirdWorkWear;
                SecondOMMBaseValue = ThirdOMMBaseValue + param.SecondWorkWear;
                FirstOMMBaseValue = SecondOMMBaseValue + param.FirstWorkWear;
                FirstOMMWorkAmount = AverageOf18 - FirstOMMBaseValue;
                WorkAmount = FirstOMMWorkAmount;
                FinalPos = SystemConfigManager.SoftwareConfig.Z_AxisTableTouchPosition + 50000 - targetThick - 100000;
                ReferencePos = FinalPos + targetThick;
                ThirdGrindWheelPos = FinalPos;
                EscapeWheelPos = ThirdGrindWheelPos - param.EscapeCutDis;
                SecondGrindWheelPos = ThirdGrindWheelPos - param.ThirdWorkWear;
                FirstGrindWheelPos = SecondGrindWheelPos - param.SecondWorkWear;
                SafetyWheelPos = FirstGrindWheelPos - param.FirstWorkWear - FirstOMMWorkAmount;
                RapidWheelPos = SafetyWheelPos - 100;
                TotalAmount = param.TotalGrindAmount;
                TargetThick = targetThick;
            }
            else if (CurrentRound == 2)
            {
                SecondOMMWorkAmount = AverageOf18 - SecondOMMBaseValue;
                WorkAmount = SecondOMMWorkAmount;
                SecondGrindWheelPos += SecondOMMWorkAmount;
                ThirdGrindWheelPos += SecondOMMWorkAmount;
                EscapeWheelPos += SecondOMMWorkAmount;
            }
            else if (CurrentRound == 3)
            {
                ThirdOMMWorkAmount = AverageOf18 - ThirdOMMBaseValue;
                WorkAmount = ThirdOMMWorkAmount;
                ThirdGrindWheelPos += ThirdOMMWorkAmount;
                EscapeWheelPos += ThirdOMMWorkAmount;
            }
            else if (CurrentRound == 4)
            {
                FourthOMMWorkAmount = AverageOf18 - FourthOMMBaseValue;
                WorkAmount = FourthOMMWorkAmount;
                CurrentRound = 1;
            }
        }
        #endregion

        #region OriginPart
        private async Task<StepResult> SpindleRotateAsync(CancellationToken ct)
        {
            try
            {
               
                await Task.Delay(10, ct);
                double speed = UsingRecipeParameter?.FirstWheelSpeed ?? 1000;
                await InventerService.SetRPMAsync(speed);
                await InventerService.RunForwardAsync();

                await CylinderManager.GetCylinder(CylinderType.SurfaceCleaningValve_Sol).ExtendAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SpindleCleaningValve_Sol).ExtendAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SuctionCupCleaningValve_Sol).ExtendAsync(ct);

                await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).ExtendAsync(ct);

                if (!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                     () => !ControlCard.IOEntity[DI.GeneralCleaningWaterDetection].Value,
                     GeneralCleaningWaterDetectionOpenTimeoutMs,
                     "整机主控阀开启超时，在规定时间内水流量信号不存在",
                     ct);
                    if (!started)
                    {
                        Logs.LogError($"整机主控阀开启失败");
                        return StepResult.Failure;
                    }
                }

                int elapsed = 0;
                const int checkInterval = 100;
                while (elapsed < InventerFrequencyReachedTimeoutMs && !InventerService.FrequencyReached)
                {
                    await Task.Delay(checkInterval, ct);
                    elapsed += checkInterval;
                }
                if (InventerService.FrequencyReached)
                {
                    Logs.LogInfo($"主轴转动成功，转速: {speed} rpm");
                    return StepResult.Success;
                }
                else
                {
                    Logs.LogError($"主轴转动超时：等待频率到达信号超时 ({InventerFrequencyReachedTimeoutMs}ms)");
                    return StepResult.Failure;
                }
               
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("主轴转动操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"主轴转动失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> TableRotateAsync(CancellationToken ct)
        {
            try
            {
                double speed = UsingRecipeParameter?.FirstTableSpeed ?? 100;
                ControlCard.SetSpeed(AxisType.Table, speed);
                await ControlCard.MoveContinueAsync(AxisType.Table, MoveDirection.正向);
                Logs.LogInfo("转台转动");
                await Task.Delay(10, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("转台转动操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"转台转动失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> TurntableCleaningValve_SolOpenAsync(CancellationToken ct)
        {
            try
            {
                if (IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Green, Level.Open);
                }
                else
                {
                    await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).ExtendAsync(ct);
                }
              
                Logs.LogInfo("转台清洗水阀打开");
                await Task.Delay(100, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("转台清洗水阀打开操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"转台清洗水阀打开失败: {ex.Message}");
                return StepResult.Failure;
            }
        }
        #endregion

        #region RapidPart
        private async Task<StepResult> WheelRapidAsync(CancellationToken ct)
            {
                try
                {
                    double speed = UsingRecipeParameter?.RapidMoveSpeed ?? 1000;
                    ControlCard.SetSpeed(AxisType.Wheel, speed * 250);
                    await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, RapidWheelPos, ct);
                    return StepResult.Success;
                }
                catch (OperationCanceledException)
                {
                    Logs.LogInfo("WheelRapidAsync 操作被取消");
                    return StepResult.Failure;
                }
                catch (Exception ex)
                {
                    Logs.LogError($"WheelRapidMove失败: {ex.Message}");
                    return StepResult.Failure;
                }
            }
        #endregion

        #region SafetyPart
        private async Task<StepResult> WheelSafetyAsync(CancellationToken ct)
            {
                try
                {
                    double speed = UsingRecipeParameter?.FirstSafetyGapSpeed ?? 10;
                    ControlCard.SetSpeed(AxisType.Wheel, speed);
                    await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, SafetyWheelPos, ct);
                    return StepResult.Success;
                }
                catch (OperationCanceledException)
                {
                    Logs.LogInfo("WheelSafetyAsync 操作被取消");
                    return StepResult.Failure;
                }
                catch (Exception ex)
                {
                    Logs.LogError($"WheelSafetyMove失败: {ex.Message}");
                    return StepResult.Failure;
                }
            }
        #endregion

        #region FirstGrindingPart
        private async Task<StepResult> WheelFirstGrindAsync(CancellationToken ct)
        {
            try
            {
                double speed = UsingRecipeParameter?.FirstFeedSpeed ?? 1000;
                ControlCard.SetSpeed(AxisType.Wheel, speed);
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, FirstGrindWheelPos, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelFirstGrindAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelFirstGrindMove失败: {ex.Message}");
                return StepResult.Failure;
            }
        }
        #endregion

        #region FirstSparkOutPart
        private async Task<StepResult> WheelFirstSparkOutAsync(CancellationToken ct)
        {
            try
            {
                double timeSec = UsingRecipeParameter?.FirstSparkOut ?? 20.0;
                var timerTask = StartSparkOutTimerAsync(ct, timeSec);
                await Task.Delay((int)(timeSec * 1000), ct);
                await timerTask;
                await ControlCard.StopAxisAsync(AxisType.Table);
                if(IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Green, Level.Close);
                }
                else
                {
                   await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).RetractAsync(ct);
                }

                Logs.LogInfo("转台清洗水阀关闭");
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelFirstSparkOutAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelFirstSparkOutMove失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> TableZeroAsync(CancellationToken ct)
        {
            try
            {
                bool success = await ControlCard.MoveToZeroAsync(AxisType.Table, ct);
                if (success)
                    return StepResult.Success;
                else
                {
                    Logs.LogError("转台回零失败：回零操作返回失败");
                    return StepResult.Failure;
                }
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("转台回零操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"转台回零异常: {ex.Message}");
                return StepResult.Failure;
            }
        }
        #endregion

        #region DressPart
   
        private async Task<StepResult> WheelChangeSpeedAndPosAsync(CancellationToken ct)
        {
            try
            {
                if (UsingRecipeParameter.AutoDress1stGrindUse)
                {
                    IsFirstDressActive = true;
                    IsFirstDressCompleted = false;
                }


                if (UsingRecipeParameter.AutoDress2ndGrindUse)
                {
                    IsSecondDressActive = true;
                    IsSecondDressCompleted = false;
                }
                if (UsingRecipeParameter.AutoDress3rdGrindUse)
                {
                    IsThirdDressActive = true;
                    IsThirdDressCompleted = false;
                }
                double speed = UsingRecipeParameter?.AutoDressWheelSpeed ?? 1000;
                await InventerService.SetRPMAsync(speed);
                speed = UsingRecipeParameter?.RapidMoveSpeed ?? 20;

                ControlCard.SetSpeed(AxisType.Wheel, speed * 250);
                double pos = SystemConfigManager.SoftwareConfig.DressWheelPosition;
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, pos, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelChangeSpeedAndPosAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelChangeSpeedAndPos失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> DressStartTurnAndUpAsync(CancellationToken ct)
        {
            try
            {
                await ControlCard.MoveAbsoluteAsync(AxisType.Dress, DressTouchPos, ct);
                await CylinderManager.GetCylinder(CylinderType.DressingToolCleaningValve_Sol).ExtendAsync(ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("DressStartTurnAndUpAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"DressStartTurnAndUp失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> DressStartCoolantAsync(CancellationToken ct)
        {
            try
            {
               await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).ExtendAsync(ct);
               await CylinderManager.GetCylinder(CylinderType.DressingToolCleaningValve_Sol).ExtendAsync(ct);
               if(!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                   () => !ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value ,
                   30000,
                   "修刀清洗水启动超时",
                   ct);
                    if (!started)
                    {
                        
                        return StepResult.Failure;
                    }
                    else
                    {
                        Logs.LogInfo($"修刀清洗水启动成功");
                        return StepResult.Success;
                    }
                }
               return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("DressStartCoolantAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"DressStartCoolant失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> DressStopCoolantAsync(CancellationToken ct)
        {
            try
            {
                await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).RetractAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.DressingToolCleaningValve_Sol).RetractAsync(ct);
                if (!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                   () => ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value,
                   30000,
                   "修刀清洗水关闭超时",
                   ct);
                    if (!started)
                    {

                        return StepResult.Failure;
                    }
                    else
                    {
                        Logs.LogInfo($"修刀清洗水关闭成功");
                        return StepResult.Success;
                    }
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("DressStopCoolantAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"DressStopCoolant失败: {ex.Message}");
                return StepResult.Failure;
            }
        }


        private async Task<StepResult> DressWearAsync(CancellationToken ct)
        {
            try
            {
                double wear = UsingRecipeParameter?.AutoDressDressWear ?? 50;
                DressTouchPos += wear;
                double speed = UsingRecipeParameter?.AutoDress2ndFeedSpeed ?? 1;
                ControlCard.SetSpeed(AxisType.Dress, speed);
                await ControlCard.MoveAbsoluteAsync(AxisType.Dress, DressTouchPos, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("DressWearAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"DressWear失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> WheelDressBackAsync(CancellationToken ct)
        {
            try
            {
                await CylinderManager.GetCylinder(CylinderType.DressingToolCleaningValve_Sol).RetractAsync(ct);
                ControlCard.SetSpeed(AxisType.Dress, 1000);
                double pos = SystemConfigManager.DressAxisParams.等待位;
                await ControlCard.MoveAbsoluteAsync(AxisType.Dress, pos, ct);
                if (UsingRecipeParameter.AutoDress1stGrindUse)
                {
                    pos = SystemConfigManager.WheelAxisParams.等待位;
                }
                if (UsingRecipeParameter.AutoDress2ndGrindUse)
                {
                    pos = FirstGrindWheelPos - (UsingRecipeParameter?.FirstSafetyGap ?? 20);
                }
                if (UsingRecipeParameter.AutoDress3rdGrindUse)
                {
                    pos = SecondGrindWheelPos - (UsingRecipeParameter?.SecondSafetyGap ?? 20);
                }
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, pos, ct);
                double speed = FirstGrindWheelPos - (UsingRecipeParameter?.SecondFeedSpeed ?? 1);
                ControlCard.SetSpeed(AxisType.Wheel, speed);

                if (UsingRecipeParameter.AutoDress1stGrindUse)
                {
                    IsFirstDressActive = false;
                    IsFirstDressCompleted = true;
                }

                if (UsingRecipeParameter.AutoDress2ndGrindUse)
                {
                    IsSecondDressActive = false;
                    IsSecondDressCompleted = true;
                }
                if (UsingRecipeParameter.AutoDress3rdGrindUse)
                {
                    IsThirdDressActive = false;
                    IsThirdDressCompleted = true;
                }
              
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelDressBackAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelDressBack失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> WheelDressChangeSpeedAsync(CancellationToken ct)
        {
            try
            {
                double speed = UsingRecipeParameter?.SecondWheelSpeed ?? 1000;
                await InventerService.SetRPMAsync(speed);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelDressChangeSpeedAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelDressChangeSpeed失败: {ex.Message}");
                return StepResult.Failure;
            }
        }
        #endregion

        #region DressPart(带参数底层)

        private async Task<StepResult> WheelChangeSpeedAndPosAsync(DressCompositeStepParameters parameters)
        {
            try
            {
                var ct = parameters.CancellationToken;
                double pos = SystemConfigManager.WheelAxisParams.允转位 > 0
                ? SystemConfigManager.WheelAxisParams.允转位
                 : 30000;
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, pos, ct);
                await InventerService.SetRPMAsync(parameters.WheelSpeed);
                if(!InventerService.IsRunning)
                {
                    await InventerService.RunForwardAsync();
                }
               
                double rapidSpeed = parameters.WheelRapidSpeed;
                ControlCard.SetSpeed(AxisType.Wheel, rapidSpeed);
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, parameters.WheelTouchPosition, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelChangeSpeedAndPosAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelChangeSpeedAndPosAsync 失败: {ex.Message}");
                return StepResult.Failure;
            }
        }
  
        private async Task<StepResult> DressStartCoolantAsync(DressCompositeStepParameters parameters)
        {
            try
            {
                var ct = parameters.CancellationToken;
                await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).ExtendAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SurfaceCleaningValve_Sol).ExtendAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.DressingToolCleaningValve_Sol).ExtendAsync(ct);
                if (!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                        () => !ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value,
                        30000,
                        "修刀清洗水启动超时",
                        ct);
                    if (!started) return StepResult.Failure;
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("DressStartCoolantAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"DressStartCoolantAsync 失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> DressStartTurnAndUpAsync(DressCompositeStepParameters parameters)
        {
            try
            {
                var ct = parameters.CancellationToken;
                double targetPos = parameters.DressTouchPosition - parameters.SafetyGap;
                ControlCard.SetSpeed(AxisType.Dress, parameters.DressRapidSpeed);
                ControlCard.SetSpeed(AxisType.DressTurn, parameters.DressTurnSpeed);
                await ControlCard.MoveContinueAsync(AxisType.DressTurn, MoveDirection.正向);
                await ControlCard.MoveAbsoluteAsync(AxisType.Dress, targetPos, ct);               
                
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("DressStartTurnAndUpAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"DressStartTurnAndUpAsync 失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> DressWearAsync(DressCompositeStepParameters parameters)
        {
            try
            {
                var ct = parameters.CancellationToken;
                parameters.DressTouchPosition += parameters.DressWear;
            
                ControlCard.SetSpeed(AxisType.Dress, parameters.DressSpeed);
                await ControlCard.MoveAbsoluteAsync(AxisType.Dress, parameters.DressTouchPosition, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("DressWearAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"DressWearAsync 失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> SparkOutAsync(DressCompositeStepParameters parameters)
        {
            try
            {
                var ct = parameters.CancellationToken;
                await StartSparkOutTimerAsync(ct, parameters.SparkOutTime);
                await Task.Delay(parameters.SparkOutTime * 1000, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("SparkOutAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"SparkOutAsync 失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> DressStopCoolantAsync(DressCompositeStepParameters parameters)
        {
            try
            {
                var ct = parameters.CancellationToken;
                await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).RetractAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.DressingToolCleaningValve_Sol).RetractAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SurfaceCleaningValve_Sol).RetractAsync(ct);
                if (!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                        () => ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value,
                        30000,
                        "修刀清洗水关闭超时",
                        ct);
                    if (!started) return StepResult.Failure;
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("DressStopCoolantAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"DressStopCoolantAsync 失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> WheelDressBackAsync(DressCompositeStepParameters parameters)
        {
            try
            {
                var ct = parameters.CancellationToken;             
                ControlCard.SetSpeed(AxisType.Dress, 1);
                parameters.DressTouchPosition -= 5;
                await ControlCard.MoveAbsoluteAsync(AxisType.Dress, parameters.DressTouchPosition, ct);
                ControlCard.SetSpeed(AxisType.Dress, parameters.DressRapidSpeed);
                double dressWaitPos = SystemConfigManager.DressAxisParams.等待位;
                await ControlCard.MoveAbsoluteAsync(AxisType.Dress, dressWaitPos, ct);
                await ControlCard.StopAxisAsync(AxisType.DressTurn);
                double WaitPos = SystemConfigManager.WheelAxisParams.允转位;
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, WaitPos, ct);

                if (UsingRecipeParameter.AutoDress1stGrindUse)
                {
                    IsFirstDressActive = false;
                    IsFirstDressCompleted = true;
                }
                if (UsingRecipeParameter.AutoDress2ndGrindUse)
                {
                    IsSecondDressActive = false;
                    IsSecondDressCompleted = true;
                }
                if (UsingRecipeParameter.AutoDress3rdGrindUse)
                {
                    IsThirdDressActive = false;
                    IsThirdDressCompleted = true;
                }

                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelDressBackAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelDressBackAsync 失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> WheelDressChangeSpeedAsync(DressCompositeStepParameters parameters)
        {
            try
            {
                var ct = parameters.CancellationToken;

                await InventerService.FreeStopAsync();
                while (InventerService.IsRunning && InventerService.CurrentFrequency < 1)
                {
                    ct.ThrowIfCancellationRequested();
                    await Task.Delay(100, ct);
                }
                await Task.Delay(8000, ct);
                double pos = SystemConfigManager.WheelAxisParams.等待位;
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, pos);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelDressChangeSpeedAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelDressChangeSpeedAsync 失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> ExecuteDressCompositeAsync(DressCompositeStepParameters parameters)
        {
            var ct = parameters.CancellationToken;
            int totalSteps = 8;
            int currentStep = 0;

            void UpdateProgress(string stepName)
            {
                currentStep++;
                double progress = (double)currentStep / totalSteps * 100;
                CurrentSubStepName = stepName;
                parameters.OnProgress?.Invoke(stepName, progress);
            }

            var dressSubSteps = new List<StepBase>();

            dressSubSteps.Add(new FuncStep("Wheel轴变速UpToDressPos", async _ =>
            {
                UpdateProgress("Wheel轴变速UpToDressPos");
                return await WheelChangeSpeedAndPosAsync(parameters);
            }));


            dressSubSteps.Add(new FuncStep("Dress轴TurnAndUpToDressTouchPos", async _ =>
            {
                UpdateProgress("Dress轴TurnAndUpToDressTouchPos");
                return await DressStartTurnAndUpAsync(parameters);
            }));


            dressSubSteps.Add(new FuncStep("DressStartCoolant", async _ =>
            {
                UpdateProgress("DressStartCoolant");
                return await DressStartCoolantAsync(parameters);
            }));

            
            dressSubSteps.Add(new FuncStep("Dress轴DressWear", async _ =>
            {
                UpdateProgress("Dress轴DressWear");
                return await DressWearAsync(parameters);
            }));

            dressSubSteps.Add(new FuncStep("SparkOut", async _ =>
            {
                UpdateProgress("SparkOut");
                return await SparkOutAsync(parameters);
            }));


            dressSubSteps.Add(new FuncStep("Wheel轴Dress轴回位", async _ =>
            {
                UpdateProgress("Wheel轴Dress轴回位");
                return await WheelDressBackAsync(parameters);
            }));

            dressSubSteps.Add(new FuncStep("DressStopCoolant", async _ =>
            {
                UpdateProgress("DressStopCoolant");
                return await DressStopCoolantAsync(parameters);
            }));


            dressSubSteps.Add(new FuncStep("Wheel轴变速", async _ =>
            {
                UpdateProgress("Wheel轴变速");
                return await WheelDressChangeSpeedAsync(parameters);
            }));

            var compositeStep = new CompositeStep("2nd Dress (Event)", dressSubSteps);

            compositeStep.SubStepStarted += subStep =>
            {
                RxApp.MainThreadScheduler.Schedule(() =>
                {
                    CurrentSubStepName = subStep.Name;
                });
            };

            return await compositeStep.RunAsync(ct);
        }

        private async void OnDressCompositeRequest(DressCompositeStepParameters parameters)
        {
            if (IsDressCompositeRunning)
            {
                Logs.LogInfo("Dress Composite 正在运行，忽略重复请求");
                parameters.OnCompleted?.Invoke(false);
                return;
            }

            try
            {
                IsDressCompositeRunning = true;
                Logs.LogInfo("开始执行 Dress Composite (事件驱动)");

                // 调用执行方法
                var result = await ExecuteDressCompositeAsync(parameters);

                parameters.OnCompleted?.Invoke(result == StepResult.Success);
                Logs.LogInfo($"Dress Composite 执行完成，结果: {result}");
            }
            catch (Exception ex)
            {
                Logs.LogError($"Dress Composite 执行失败: {ex.Message}");
                parameters.OnCompleted?.Invoke(false);
            }
            finally
            {
                IsDressCompositeRunning = false;
            }
        }

        #endregion

        #region SecondGrindingPart
        private async Task<StepResult> SecondWheelTableChangeSpeedAsync(CancellationToken ct)
        {
            try
            {
                double speed = UsingRecipeParameter?.SecondWheelSpeed ?? 1000;
                await InventerService.SetRPMAsync(speed);
                speed = UsingRecipeParameter?.SecondTableSpeed ?? 200;
                ControlCard.SetSpeed(AxisType.Table, speed);
                await ControlCard.MoveContinueAsync(AxisType.Table, MoveDirection.正向);
                if (IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Green, Level.Open);
                }
                else
                {
                    await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).ExtendAsync(ct);
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("SecondWheelTableChangeSpeedAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"SecondWheelTableChangeSpeed失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> WheelSecondGrindAsync(CancellationToken ct)
        {
            try
            {
                double speed = UsingRecipeParameter?.SecondFeedSpeed ?? 1000;
                ControlCard.SetSpeed(AxisType.Wheel, speed);
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, SecondGrindWheelPos, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelSecondGrindAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelSecondGrindMove失败: {ex.Message}");
                return StepResult.Failure;
            }
        }
        #endregion

        #region SecondSparkOutPart
        private async Task<StepResult> WheelSecondSparkOutAsync(CancellationToken ct)
        {
            try
            {
                double timeSec = UsingRecipeParameter?.SecondSparkOut ?? 20.0;
                var timerTask = StartSparkOutTimerAsync(ct, timeSec);
                await Task.Delay((int)(timeSec * 1000), ct);
                await timerTask;
                await ControlCard.StopAxisAsync(AxisType.Table);
                if (IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Green, Level.Close);
                }
                else
                {
                    await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).RetractAsync(ct);
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelSecondSparkOutAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelSecondSparkOutMove失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        #endregion

        #region ThirdGrindingPart

        private async Task<StepResult> WheelAfter3rdOMMBackToPosAsync(CancellationToken ct)
        {
            try
            {
                double newSpeed = UsingRecipeParameter?.RapidMoveSpeed ?? 1000;
                ControlCard.SetSpeed(AxisType.Wheel, newSpeed * 250);

                double  pos = SecondGrindWheelPos - (UsingRecipeParameter?.SecondSafetyGap ?? 20);
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, pos, ct);

                double speed = UsingRecipeParameter?.ThirdFeedSpeed ?? 1000;
                ControlCard.SetSpeed(AxisType.Wheel, speed);

                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelDressBackAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelDressBack失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> ThirdWheelTableChangeSpeedAsync(CancellationToken ct)
        {
            try
            {
                double speed = UsingRecipeParameter?.ThirdWheelSpeed ?? 1000;
                await InventerService.SetRPMAsync(speed);
                speed = UsingRecipeParameter?.ThirdTableSpeed ?? 200;
                ControlCard.SetSpeed(AxisType.Table, speed);
                await ControlCard.MoveContinueAsync(AxisType.Table, MoveDirection.正向);

                if (IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Green, Level.Open);
                }
                else
                {
                    await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).ExtendAsync(ct);
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("ThirdWheelTableChangeSpeedAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"ThirdWheelTableChangeSpeed失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> WheelThirdGrindAsync(CancellationToken ct)
        {
            try
            {
                double speed = UsingRecipeParameter?.ThirdFeedSpeed ?? 1000;
                ControlCard.SetSpeed(AxisType.Wheel, speed);
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, ThirdGrindWheelPos, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelThirdGrindAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelThirdGrindMove失败: {ex.Message}");
                return StepResult.Failure;
            }
        }
        #endregion

        #region ThirdSparkOutPart
        private async Task<StepResult> WheelThirdSparkOutAsync(CancellationToken ct)
        {
            try
            {
                double timeSec = UsingRecipeParameter?.ThirdSparkOut ?? 20.0;
                var timerTask = StartSparkOutTimerAsync(ct, timeSec);
                await Task.Delay((int)(timeSec * 1000), ct);
                await timerTask;
                await ControlCard.StopAxisAsync(AxisType.Table);
                if (IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Green, Level.Close);
                }
                else
                {
                    await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).RetractAsync(ct);
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelThirdSparkOutAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelThirdSparkOutMove失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        #endregion

        #region EscapePart

        private async Task<StepResult> WheelEscapeAsync(CancellationToken ct)
        {
            try
            {
                double speed = UsingRecipeParameter?.EscapeCutSpeed ?? 1;
                ControlCard.SetSpeed(AxisType.Wheel, speed);
                double pos = ThirdGrindWheelPos - UsingRecipeParameter?.EscapeCutDis ?? 5;
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, pos, ct);

                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("WheelEscapeAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"WheelEscapeMove失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        #endregion

        #region UnLoadingPart

        private async Task<StepResult> VacuumStopAsync(CancellationToken ct)
        {
            try
            {     
               if (ct.IsCancellationRequested)
                {
                    Logs.LogWarning("VacuumStop启动时取消令牌已被请求取消");
                    return StepResult.Failure;
                }


                var tasks = vacuumStopChannels.Select(channel => BreakVacuumChannelAsync(channel, ct));



                bool[] results = await Task.WhenAll(tasks);
                if (results.All(r => r))
                {
                    Logs.LogInfo("破真空完成");
                    await Task.Delay(VacuumReleaseDelayMs, ct);
                    return StepResult.Success;
                }
                else
                {
                    Logs.LogError("部分或全部破真空失败");
                    return StepResult.Failure;
                }
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("VacuumStopAsync 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"VacuumStopAsync 失败: {ex.Message}");
                return StepResult.Failure;
            }
        }

        private async Task<StepResult> UnLoadInitAsync(CancellationToken ct)
        {
            try
            {
                await InventerService.FreeStopAsync(true);

                double speed = UsingRecipeParameter?.RapidMoveSpeed ?? 1000;
                ControlCard.SetSpeed(AxisType.Wheel, speed * 1000);
                double pos = SystemConfigManager.WheelAxisParams.等待位;
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, pos, ct);

                await ControlCard.StopAxisAsync(AxisType.Table);
                await InventerService.FreeStopAsync(true);

                await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).RetractAsync(ct);

                if (!IsHandwareDemoPlatForm)
                {
                    await CylinderManager.GetCylinder(CylinderType.VacuumHandler_Sol).RetractAsync(ct);

                    var unloadPos = SystemConfigManager.OperationConfig.HandlerUnloadingPositionDeg;
                    if (Math.Abs(unloadPos) > 0.001)
                    {
                        if (!await EnsureHandlerTransferSafeAsync(ct))
                            return StepResult.Failure;
                        if (!await MoveTableToPositionAsync(unloadPos, ct, "下料位"))
                            return StepResult.Failure;
                    }
                }

                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("UnLoadInit 操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"UnLoadInit 失败: {ex.Message}");
                return StepResult.Failure;
            }
        }
        #endregion

        private async Task<StepResult> WaitSignal(CancellationToken ct)
        {
            try
            {
                IsFirstDressActive = false;
                IsFirstDressCompleted = false;
                IsSecondDressActive = false;
                IsSecondDressCompleted = false;
                IsThirdDressActive = false;
                IsThirdDressCompleted = false;
                if (IsHandwareDemoPlatForm)
                {
                    SetPlatFormLight(PlatFormColor.Green,Level.Close);
                }
                else
                {
                    await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).RetractAsync(ct);
                }
                   
                await InventerService.FreeStopAsync(true);
                double speed = UsingRecipeParameter?.RapidMoveSpeed ?? 1000;
                ControlCard.SetSpeed(AxisType.Wheel, speed * 250);
                await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, 0, ct);

                await CylinderManager.GetCylinder(CylinderType.SurfaceCleaningValve_Sol).RetractAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).RetractAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SpindleCleaningValve_Sol).RetractAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SuctionCupCleaningValve_Sol).RetractAsync(ct);

                await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).RetractAsync(ct);


                if (!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                     () => !ControlCard.IOEntity[DI.GeneralCleaningWaterDetection].Value,
                     30000,
                     "整机主控阀关闭超时，在规定时间内水流量信号还是存在",
                     ct);
                    if (!started)
                    {
                        Logs.LogError($"整机主控阀关闭失败");
                        return StepResult.Failure;
                    }
                }

                await ControlCard.StopAxisAsync(AxisType.Table);
                while (ControlCard.IOEntity[DI.PanelVacuum1SuctionButton].Value && !ct.IsCancellationRequested)
                    await Task.Delay(50, ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("等待信号操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"等待信号: {ex.Message}");
                return StepResult.Failure;
            }
        }
        private void OnEmergencyStopTriggered()
        {

            RxApp.MainThreadScheduler.Schedule(() => HandleEmergencyStop());
        }
        private void OnTorqueAccidentExceeded(double torque)
        {
            RxApp.MainThreadScheduler.Schedule(() =>
            {
                Logs.LogWarning($"扭矩超过事故阈值 ({torque}%)，执行紧急处理");
                HandleEmergencyStop(); 
            });
        }
        private void HandleEmergencyStop()
        {
          
            Logs.LogWarning("!!! 急停按钮被按下，开始处理 Wheel 轴 Escape 和回等待位 !!!");

          
            lock (_emergencyLock)
            {
                if (_isEmergencyProcessing) return;
                _isEmergencyProcessing = true;
            }
         
            CarChain?.Stop();

         
        
            _ = Task.Run(async () =>
            {
                try
                {

                    await  ControlCard.StopAxisAsync(AxisType.Wheel, StopMode.紧急停止);

                    double escapePos = ControlCard.GetActualPosition((ushort)AxisType.Wheel) - (UsingRecipeParameter?.EscapeCutDis ?? 5);
                    double escapeSpeed = UsingRecipeParameter?.EscapeCutSpeed ?? 1;
        
                    ControlCard.SetSpeed(AxisType.Wheel, escapeSpeed);
                    await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, escapePos, CancellationToken.None);

                    double rapidSpeed = UsingRecipeParameter?.RapidMoveSpeed ?? 1000;
                    ControlCard.SetSpeed(AxisType.Wheel, rapidSpeed * 250);
                    double waitPos = SystemConfigManager.WheelAxisParams.等待位;
                    await ControlCard.MoveAbsoluteAsync(AxisType.Wheel, waitPos, CancellationToken.None);

                    Logs.LogInfo("急停处理后 Wheel 轴已回到等待位");
                    _workflow.GlobalModeController.Fire(GlobalTrigger.EnterIdle);
                    await StopAllAndResetAsync();
                  
                }
                catch (Exception ex)
                {
                    Logs.LogError($"急停处理 Wheel 轴运动失败: {ex.Message}");
                }
                finally
                {
                    lock (_emergencyLock) _isEmergencyProcessing = false;
                }
            });
        }
        private void OnStartButtonPressed()
        {
            RxApp.MainThreadScheduler.Schedule(async () =>
            {
                if (_isInMachineIOView) return;

                Logs.LogInfo("硬件启动按钮按下，尝试启动自动流程");
                if (_workflow.GlobalModeController.CurrentMode == GlobalMode.Idle)
                {
                    await ExecuteAsync();
                }
                else
                {
                    Logs.LogInfo("当前模式不是 Idle，忽略启动请求");
                }
            });
        }
        private void OnStopButtonPressed()
        {
            RxApp.MainThreadScheduler.Schedule(async () =>
            {
                if (_isInMachineIOView) return;
                Logs.LogInfo("硬件停止按钮按下，停止自动流程");
                if (_workflow.GlobalModeController.CurrentMode == GlobalMode.Auto)
                {
                    if (SystemConfigManager.SoftwareConfig.UseOperationFsm)
                        await AbortOperationAsync("硬件停止");
                    else
                        await StopAllAndResetAsync();
                    _workflow.GlobalModeController.Fire(GlobalTrigger.EnterIdle);
                }
                else
                {
                    Logs.LogInfo("当前模式不是 Auto，忽略停止请求");
                }
            });
        }
        private async Task<bool> BuildVacuumChannelAsync(VacuumStartChannel channel, CancellationToken ct)
        {
            try
            {
                Logs.LogInfo($"[真空诊断] 通道{channel.Name}建真空开始：步骤1=启泵并等运行反馈（尚未开主控阀）");
                Logs.LogInfo($"启动真空泵{channel.Name}...");
                bool pumpStarted = await StartVacuumPumpAsync(ct, channel.PumpIndex);
                if (!pumpStarted)
                {
                    Logs.LogError($"真空泵{channel.Name}启动失败，无法建立真空");
                    return false;
                }

                Logs.LogInfo($"[真空诊断] 通道{channel.Name}步骤2=关压力表阀（泵已运行）");
                var pressureGauge = CylinderManager.GetCylinder(channel.PressureGauge);
                Logs.LogInfo($"关闭压力表电磁阀{channel.Name}");
                await pressureGauge.RetractAsync(ct);

                Logs.LogInfo($"[真空诊断] 通道{channel.Name}步骤3=关破真空阀");
                var breakValve = CylinderManager.GetCylinder(channel.BreakValve);
                Logs.LogInfo($"关闭破真空阀{channel.Name}");
                await breakValve.RetractAsync(ct);

                Logs.LogInfo($"[真空诊断] 通道{channel.Name}步骤4=开真空主控阀（此时才开吸真空通路）");
                var mainValve = CylinderManager.GetCylinder(channel.MainValve);
                Logs.LogInfo($"打开真空主控阀{channel.Name}");
                await mainValve.ExtendAsync(ct);

                var pressureRaw = ControlCard.IOEntity[channel.PressureDi].Value;
                Logs.LogInfo(
                    $"[真空诊断] 通道{channel.Name}步骤5=等表压 当前表压DI={(pressureRaw ? "无真空(true)" : "有真空(false)")}");
                Logs.LogInfo($"等待真空压力{channel.Name}建立...");
                bool pressureReached = await WaitForConditionAsync(
                    () => !ControlCard.IOEntity[channel.PressureDi].Value,
                    10000,
                    $"真空压力{channel.Name}建立超时，未达到所需真空度",
                    ct);
                if (!pressureReached)
                {
                    var finalRaw = ControlCard.IOEntity[channel.PressureDi].Value;
                    Logs.LogError(
                        $"[真空诊断] 通道{channel.Name}表压超时 表压DI={(finalRaw ? "无真空(true)" : "有真空(false)")}");
                    Logs.LogError($"真空压力{channel.Name}建立失败");
                    return false;
                }
                Logs.LogInfo($"[真空诊断] 通道{channel.Name}建真空完成");
                Logs.LogInfo($"真空压力{channel.Name}已建立");
                EventAggregator.GetEvent<VacuumStateChangedEvent>().Publish((channel.PumpIndex, true));
                return true;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo($"真空通道{channel.Name}操作被取消");
                return false;
            }
            catch (Exception ex)
            {
                Logs.LogError($"真空通道{channel.Name}发生异常: {ex.Message}");
                return false;
            }
        }
        /// <summary>实体面板抽真空：MachineIO 页内忽略。</summary>
        private void OnHardwarePanelVacuumSuction(int channel)
        {
            if (_isInMachineIOView) return;
            OnPanelVacuumSuctionButtonPressed(channel);
        }

        /// <summary>实体面板破真空：MachineIO 页内忽略。</summary>
        private void OnHardwarePanelVacuumBreak(int channel)
        {
            if (_isInMachineIOView) return;
            OnPanelVacuumBreakButtonPressed(channel);
        }

        /// <summary>抽真空请求（面板事件 / Manual / MachineIO 一键 On）。</summary>
        private void OnPanelVacuumSuctionButtonPressed(int channel)
        {
            RxApp.MainThreadScheduler.Schedule(async () =>
            {
                Logs.LogInfo($"面板抽真空{channel}按钮按下");

       
                if (_workflow.GlobalModeController.CurrentMode == GlobalMode.Auto)
                {
                    Logs.LogInfo($"当前模式是Auto，忽略面板抽真空{channel}请求");
                    return;
                }

       
                if (_isVacuumBuilding[channel]) return;
                _isVacuumBuilding[channel] = true;

                try
                {
             
                    if (channel < 1 || channel > vacuumStartChannels.Length)
                    {
                        Logs.LogError($"无效的通道号: {channel}");
                        return;
                    }

                    var channelConfig = vacuumStartChannels[channel - 1];
                    bool success = await BuildVacuumChannelAsync(channelConfig, CancellationToken.None);
                    if (success)
                        Logs.LogInfo($"第{channel}路抽真空成功");
                    else
                        Logs.LogError($"第{channel}路抽真空失败");
                }
                finally
                {
                    _isVacuumBuilding[channel] = false;
                }
            });
        }
        private async Task<bool> BreakVacuumChannelAsync(VacuumStopChannel channel, CancellationToken ct)
        {
            try
            {
         
                var mainValve = CylinderManager.GetCylinder(channel.MainValve);
                await mainValve.RetractAsync(ct);

                var closeMs = SystemConfigManager?.OperationConfig?.VacuumCloseTimeMs ?? 500;
                if (closeMs > 0)
                    await Task.Delay(closeMs, ct);
             
                var gauge = CylinderManager.GetCylinder(channel.PressureGauge);
                await gauge.ExtendAsync(ct);

                var breakValve = CylinderManager.GetCylinder(channel.BreakValve);
                Logs.LogInfo($"打开转盘真空破{channel.Name}");
                await breakValve.ExtendAsync(ct);

                var exhaustMs = SystemConfigManager?.OperationConfig?.VacuumExhaustTimeMs ?? 2000;
                if (exhaustMs > 0)
                    await Task.Delay(exhaustMs, ct);
              
                Logs.LogInfo($"等待真空压力{channel.Name}恢复常压...");
                bool pressureReached = await WaitForConditionAsync(
                    () => ControlCard.IOEntity[channel.PressureDi].Value,
                    VacuumReleaseTimeoutMs,
                    $"真空压力{channel.Name}恢复超时，未恢复到常压",
                    ct);
                if (!pressureReached)
                {
                    Logs.LogError($"破真空{channel.Name}失败");
                    await breakValve.RetractAsync(ct);
                    return false;
                }

                await  StopVacuumPumpAsync(ct,channel.PumpIndex);
                EventAggregator.GetEvent<VacuumStateChangedEvent>().Publish((channel.PumpIndex, false));
                Logs.LogInfo($"破真空{channel.Name}成功");
                return true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"停止单路真空异常: {ex.Message}");
                return false;
            }
        }
        /// <summary>破真空请求（面板事件 / Manual / MachineIO 一键 Off）。</summary>
        private void OnPanelVacuumBreakButtonPressed(int channel)
        {
            RxApp.MainThreadScheduler.Schedule(async () =>
            {
                Logs.LogInfo($"面板破真空{channel}按钮按下");

               
                if (_workflow.GlobalModeController.CurrentMode == GlobalMode.Auto)
                {
                    Logs.LogInfo($"当前模式是 Auto，忽略面板破真空{channel}请求");
                    return;
                }

                if (!_isVacuumBreaking.TryAdd(channel, true))
                {
                    Logs.LogInfo($"第{channel}路破真空正在进行中，忽略重复请求");
                    return;
                }

                try
                {
                    if (channel < 1 || channel > vacuumStopChannels.Length)
                    {
                        Logs.LogError($"无效的通道号: {channel}");
                        return;
                    }

                    var channelConfig = vacuumStopChannels[channel - 1];
                    bool success = await BreakVacuumChannelAsync(channelConfig, CancellationToken.None);
                    if (success)
                        Logs.LogInfo($"第{channel}路破真空成功");
                    else
                        Logs.LogError($"第{channel}路破真空失败");
                }
                finally
                {
                    _isVacuumBreaking.TryRemove(channel, out _);
                }
            });
        }
        private void OnPanelDoorOpenButton_OPENButtonPressed()
        {
            RxApp.MainThreadScheduler.Schedule(async () =>
            {
                if (_isInMachineIOView) return;

                if (_workflow.GlobalModeController.CurrentMode == GlobalMode.Auto)
                {
                    Logs.LogInfo($"当前模式是 Auto，忽略面板开门按钮请求");
                    return;
                }

             

                Logs.LogInfo($"面板开门按钮按下");

                try
                {
                    double outerPos = SystemConfigManager.OutterDoorAxisParams.等待位;

                    double innerPos = SystemConfigManager.InnerWaterDoorAxisParams.等待位;

                    if (double.IsNaN(outerPos) || double.IsNaN(innerPos))
                    {
                        Logs.LogError("开门参数未配置");
                        return;
                    }
                    await CylinderManager.GetCylinder(CylinderType.FrontDoorCloseButton_White).RetractAsync();

                    bool innerOk = await ControlCard.MoveAbsoluteAsync(AxisType.InnerWaterDoor, innerPos);
                    if (!innerOk) { Logs.LogError("内门移动失败"); return; }

                    bool outerOk = await ControlCard.MoveAbsoluteAsync(AxisType.OutterDoor, outerPos);
                    if (!outerOk) { Logs.LogError("外门移动失败"); return; }

                   
                    
                    await  CylinderManager.GetCylinder(CylinderType.FrontDoorOpenButton_White).ExtendAsync() ;
                   

                }
                catch (Exception ex)
                {

                    Logs.LogError($"面板开门按钮执行失败，报错{ex}");
                }
                finally
                {
                    ;
                }

            });
        }
        private void OnPanelDoorCloseButton_CLOSEButtonPressed()
        {
            RxApp.MainThreadScheduler.Schedule(async () =>
            {

                if (_isInMachineIOView) return;
                if (_workflow.GlobalModeController.CurrentMode == GlobalMode.Auto)
                {
                    Logs.LogInfo($"当前模式是 Auto，忽略面板关门按钮请求");
                    return;
                }

            

                Logs.LogInfo($"面板关门按钮按下");

                try
                {
                    double outerPos = SystemConfigManager.OutterDoorAxisParams.工作位;

                    double innerPos = SystemConfigManager.InnerWaterDoorAxisParams.工作位;

                    if (double.IsNaN(outerPos) || double.IsNaN(innerPos))
                    {
                        Logs.LogError("关门参数未配置");
                        return;
                    }

                    await CylinderManager.GetCylinder(CylinderType.FrontDoorOpenButton_White).RetractAsync();
             

                    bool innerOk = await ControlCard.MoveAbsoluteAsync(AxisType.InnerWaterDoor, innerPos);
                    if (!innerOk) { Logs.LogError("内门关门失败"); return; }

                    bool outerOk = await ControlCard.MoveAbsoluteAsync(AxisType.OutterDoor, outerPos);
                    if (!outerOk) { Logs.LogError("外门关门失败"); return; }

                    await CylinderManager.GetCylinder(CylinderType.FrontDoorCloseButton_White).ExtendAsync();
                }
                catch (Exception ex)
                {

                    Logs.LogError($"面板关门按钮执行失败，报错{ex}");
                }
                finally
                {
                   ;
                }

            });
        }

        private void OnSafetyDoorStateChanged(bool isClosed)
        {
            if (_isInMachineIOView) return;

            if (_workflow.GlobalModeController.CurrentMode == GlobalMode.Auto)
            {
                if(!isClosed)
                {
          
                    Logs.LogError($"Auto模式下安全门被打开");
                }
              
                
            }
        }

        private void OnVacuumAlarmChanged(bool isAlarm)
        {
            IsVacuumPumpAlarm = isAlarm;
            VacuumAlarmMessage = isAlarm ? "真空泵报警！" : "真空泵正常";
            if (isAlarm)
            {
                Logs.LogError("真空泵报警触发，请检查！");
             
            }
        }

        private async void OnDressCoolantStartRequest()
        {
            var result = await DressStartCoolantAsync(CancellationToken.None);
            if (result == StepResult.Success)
                Logs.LogInfo("Dress Coolant 启动成功");
            else
                Logs.LogError("Dress Coolant 启动失败");
        }

        private async void OnDressCoolantStopRequest()
        {
            var result = await DressStopCoolantAsync(CancellationToken.None);
            if (result == StepResult.Success)
                Logs.LogInfo("Dress Coolant 停止成功");
            else
                Logs.LogError("Dress Coolant 停止失败");
        }

        private async void OnClearWaterStartRequest()
        {
            var result = await ClearWaterStartAsync(CancellationToken.None);
            if (result == StepResult.Success)
                Logs.LogInfo("Dress Coolant 启动成功");
            else
                Logs.LogError("Dress Coolant 启动失败");
        }

        private async void OnClearWaterStopRequest()
        {
            var result = await ClearWaterStopAsync(CancellationToken.None);
            if (result == StepResult.Success)
                Logs.LogInfo("Dress Coolant 停止成功");
            else
                Logs.LogError("Dress Coolant 停止失败");
        }

        private async void OnCoolantStartRequest()
        {
            var result = await CoolantStartAsync(CancellationToken.None);
            if (result == StepResult.Success)
            {
                await CylinderManager.GetCylinder(CylinderType.CoolingWaterButton_White).ExtendAsync();
                Logs.LogInfo("Dress Coolant 启动成功");
            } 
            else
            {
                Logs.LogError("Dress Coolant 启动失败");
            }
              
        }

        private async void OnCoolantStopRequest()
        {
            var result = await CoolantStopAsync(CancellationToken.None);
            if (result == StepResult.Success)
            {
                await CylinderManager.GetCylinder(CylinderType.CoolingWaterButton_White).RetractAsync();
                Logs.LogInfo("Dress Coolant 停止成功");
            }         
            else
            {
                Logs.LogError("Dress Coolant 停止失败");
            }
               
        }

        private async void OnAirDamperStopRequest()
        {
            var result = await AirDamperStopAsync(CancellationToken.None);
            if (result == StepResult.Success)
                Logs.LogInfo("Dress Coolant 停止成功");
            else
                Logs.LogError("Dress Coolant 停止失败");
        }

        private async void OnAirDamperStartRequest()
        {
            var result = await AirDamperStartAsync(CancellationToken.None);
            if (result == StepResult.Success)
                Logs.LogInfo("Dress Coolant 停止成功");
            else
                Logs.LogError("Dress Coolant 停止失败");
        }


        private async Task<StepResult> ClearWaterStartAsync(CancellationToken ct)
        {
            try
            {
                await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).ExtendAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SuctionCupCleaningValve_Sol).ExtendAsync(ct);
             
                if (!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                   () => !ControlCard.IOEntity[DI.GeneralCleaningWaterDetection].Value &&
                         !ControlCard.IOEntity[DI.SuctionCupLubricationFlowAlarm].Value ,
                         
                   30000,
                   "界面清洗水启动超时",
                   ct);
                    if (!started)
                    {

                        return StepResult.Failure;
                    }
                    else
                    {
                        Logs.LogInfo($"界面清洗水启动成功");
                        return StepResult.Success;
                    }
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("界面清洗水操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"界面清洗水启动失败: {ex.Message}");
                return StepResult.Failure;
            }
        }


        private async Task<StepResult> ClearWaterStopAsync(CancellationToken ct)
        {
            try
            {
               
                await CylinderManager.GetCylinder(CylinderType.SuctionCupCleaningValve_Sol).RetractAsync(ct);
              
                if (!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                   () =>
                        
                         !ControlCard.IOEntity[DI.SuctionCupLubricationFlowAlarm].Value,
                        
                   30000,
                   "界面清洗水关闭超时",
                   ct);
                    if (!started)
                    {

                        return StepResult.Failure;
                    }
                    else
                    {
                        Logs.LogInfo($"界面清洗水关闭成功");
                        return StepResult.Success;
                    }
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("界面清洗水操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"界面清洗水关闭失败: {ex.Message}");
                return StepResult.Failure;
            }

        }

        private async Task<StepResult> AirDamperStartAsync(CancellationToken ct)
        {
            try
            {
              
                await CylinderManager.GetCylinder(CylinderType.AirDamperValve_Sol).ExtendAsync(ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("界面清洗水操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"界面清洗水启动失败: {ex.Message}");
                return StepResult.Failure;
            }
        }


        private async Task<StepResult> AirDamperStopAsync(CancellationToken ct)
        {
            try
            {

                await CylinderManager.GetCylinder(CylinderType.AirDamperValve_Sol).RetractAsync(ct);
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("界面清洗水操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"界面清洗水关闭失败: {ex.Message}");
                return StepResult.Failure;
            }

        }



        private async Task<StepResult> CoolantStartAsync(CancellationToken ct)
        {
            try
            {
                await CylinderManager.GetCylinder(CylinderType.MainControlValve_Sol).ExtendAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).ExtendAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SurfaceCleaningValve_Sol).ExtendAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SuctionCupCleaningValve_Sol).ExtendAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SpindleCleaningValve_Sol).ExtendAsync(ct);

                if (!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                   () => !ControlCard.IOEntity[DI.GeneralCleaningWaterDetection].Value &&
                         !ControlCard.IOEntity[DI.SpindleWaterCircuitFlowAlarm].Value &&
                         !ControlCard.IOEntity[DI.ToothSurfaceCleaningFlowAlarm].Value &&
                         !ControlCard.IOEntity[DI.SuctionCupLubricationFlowAlarm].Value &&
                         !ControlCard.IOEntity[DI.TurntableCleaningFlowAlarm].Value,
                   30000,
                   "界面清洗水启动超时",
                   ct);
                    if (!started)
                    {

                        return StepResult.Failure;
                    }
                    else
                    {
                        Logs.LogInfo($"界面清洗水启动成功");
                        return StepResult.Success;
                    }
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("界面清洗水操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"界面清洗水启动失败: {ex.Message}");
                return StepResult.Failure;
            }
        }


        private async Task<StepResult> CoolantStopAsync(CancellationToken ct)
        {
            try
            {
                await CylinderManager.GetCylinder(CylinderType.TurntableCleaningValve_Sol).RetractAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SurfaceCleaningValve_Sol).RetractAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SuctionCupCleaningValve_Sol).RetractAsync(ct);
                await CylinderManager.GetCylinder(CylinderType.SpindleCleaningValve_Sol).RetractAsync(ct);

                if (!IsHandwareDemoPlatForm)
                {
                    bool started = await WaitForConditionAsync(
                   () =>
                         !ControlCard.IOEntity[DI.SpindleWaterCircuitFlowAlarm].Value &&
                         !ControlCard.IOEntity[DI.ToothSurfaceCleaningFlowAlarm].Value &&
                         !ControlCard.IOEntity[DI.SuctionCupLubricationFlowAlarm].Value &&
                         !ControlCard.IOEntity[DI.TurntableCleaningFlowAlarm].Value,
                   30000,
                   "界面清洗水关闭超时",
                   ct);
                    if (!started)
                    {

                        return StepResult.Failure;
                    }
                    else
                    {
                        Logs.LogInfo($"界面清洗水关闭成功");
                        return StepResult.Success;
                    }
                }
                return StepResult.Success;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo("界面清洗水操作被取消");
                return StepResult.Failure;
            }
            catch (Exception ex)
            {
                Logs.LogError($"界面清洗水关闭失败: {ex.Message}");
                return StepResult.Failure;
            }

        }
        private void OnMachineIOViewStateChanged(bool isEntering)
        {
            _isInMachineIOView = isEntering;

            if (_isInMachineIOView)
                Logs.LogInfo("MachineIOView entered - ControlCard events will be ignored");
            else
                Logs.LogInfo("MachineIOView exited - ControlCard events will be processed");
        }

        /// <summary>四测高探针并行伸降；校验发令返回值与气缸到位状态，成功返回 true。</summary>
        private async Task<bool> ExecuteProbeActionAsync(string direction, CancellationToken ct = default)
        {
            Logs.LogInfo($"OperationViewModel 收到探针动作: {direction}");
            try
            {
                var probes = MeasureProbeCylinders
                    .Select(t => CylinderManager.GetCylinder(t))
                    .ToArray();

                if (direction == "Down")
                {
                    var results = await Task.WhenAll(probes.Select(p => p.ExtendAsync(ct)));
                    if (results.Any(r => !r))
                    {
                        var failed = MeasureProbeCylinders
                            .Where((t, i) => !results[i])
                            .Select(t => t.ToString());
                        Logs.LogError($"探针下降发令失败: {string.Join(", ", failed)}");
                        return false;
                    }

                    var notExtended = MeasureProbeCylinders
                        .Where(t => !CylinderManager.GetCylinder(t).Status.IsExtended)
                        .Select(t => t.ToString())
                        .ToList();
                    if (notExtended.Count > 0)
                    {
                        Logs.LogError($"探针下降未到位: {string.Join(", ", notExtended)}");
                        return false;
                    }

                    Logs.LogInfo("探针下降完成");
                    return true;
                }

                if (direction == "Up")
                {
                    var results = await Task.WhenAll(probes.Select(p => p.RetractAsync(ct)));
                    if (results.Any(r => !r))
                    {
                        var failed = MeasureProbeCylinders
                            .Where((t, i) => !results[i])
                            .Select(t => t.ToString());
                        Logs.LogError($"探针上升发令失败: {string.Join(", ", failed)}");
                        return false;
                    }

                    var notRetracted = MeasureProbeCylinders
                        .Where(t => !CylinderManager.GetCylinder(t).Status.IsRetracted)
                        .Select(t => t.ToString())
                        .ToList();
                    if (notRetracted.Count > 0)
                    {
                        Logs.LogError($"探针上升未到位: {string.Join(", ", notRetracted)}");
                        return false;
                    }

                    Logs.LogInfo("探针上升完成");
                    return true;
                }

                Logs.LogWarning($"未知的探针方向: {direction}");
                return false;
            }
            catch (OperationCanceledException)
            {
                Logs.LogInfo($"探针动作被取消 ({direction})");
                throw;
            }
            catch (Exception ex)
            {
                Logs.LogError($"探针动作失败 ({direction}): {ex.Message}");
                throw;
            }
        }

        private void OnWheelWearLimitExceeded(object sender, WheelWearLimitExceededEventArgs e)
        {
            var key = _recipeService.UsingRecipe?.RecipeFullName ?? string.Empty;
            if (string.Equals(_wheelWearAlertRecipeKey, key, StringComparison.Ordinal))
                return;
            _wheelWearAlertRecipeKey = key;

            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
                ShowWheelWearLimitDialog(e.Accumulated, e.MaxLimit);
            else
                dispatcher.BeginInvoke(new Action(() => ShowWheelWearLimitDialog(e.Accumulated, e.MaxLimit)));
        }

        /// <summary>FSM 预分配/Wear 写入 MeasureContext 后刷新 Operation 厚度显示。</summary>
        private void OnMeasureAllocationChanged(object sender, EventArgs e)
        {
            var ctx = _operationDevice?.MeasureContext;
            if (ctx == null || !ctx.PreallocationDone)
                return;

            void ApplyOnUi()
            {
                MaxThick = ctx.T0;
                TargetThick = ctx.TargetThick;
            }

            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
                ApplyOnUi();
            else
                dispatcher.BeginInvoke(new Action(ApplyOnUi));
        }

        /// <summary>FailChain：异步弹窗并同步暂停 UI（防堵 FSM 线程）。</summary>
        private void OnFsmChainFailed(object sender, OperationFsmFailEventArgs e)
        {
            if (_fsmFailDialogShown)
                return;
            _fsmFailDialogShown = true;

            void ApplyOnUi()
            {
                IsFsmPaused = true;
                PauseButtonText = "继续";
                ShowFsmFailDialog(e);
            }

            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null)
            {
                ApplyOnUi();
                return;
            }

            dispatcher.BeginInvoke(new Action(ApplyOnUi));
        }

        /// <summary>显示主链失败详情（位置 + FailChain 原文）。</summary>
        private static void ShowFsmFailDialog(OperationFsmFailEventArgs e)
        {
            MessageBox.Show(
                $"位置：{e.MainState}.{e.SubState}\n详情：{e.Message}",
                "Operation 主链失败",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        private void TryAlertWheelWearLimitIfNeeded()
        {
            var p = _recipeService.UsingRecipe?.Parameters;
            if (p == null || p.WheelWearMaxLimit <= 0 || p.WheelWearAccumulated < p.WheelWearMaxLimit)
                return;

            OnWheelWearLimitExceeded(
                _operationDevice,
                new WheelWearLimitExceededEventArgs(p.WheelWearAccumulated, p.WheelWearMaxLimit));
        }

        private static void ShowWheelWearLimitDialog(double accumulated, double maxLimit)
        {
            MessageBox.Show(
                $"砂轮累计磨损 {accumulated:F1}μm 已达上限 {maxLimit:F1}μm，请更换砂轮并在配方页清零。",
                "砂轮磨损提醒",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        public void Dispose()
        {
            try
            {
                _fsmMonitorCts?.Cancel();
                _fsmMonitorCts?.Dispose();
                _fsmMonitorCts = null;
            }
            catch { /* ignore */ }

            try
            {
                _fsmStatusWindow?.Close();
                _fsmStatusWindow = null;
            }
            catch { /* ignore */ }

            _timerSubscription?.Dispose();

            if (_operationDevice != null)
            {
                _operationDevice.WheelWearLimitExceeded -= OnWheelWearLimitExceeded;
                _operationDevice.FsmChainFailed -= OnFsmChainFailed;
                _operationDevice.MeasureAllocationChanged -= OnMeasureAllocationChanged;
            }

            _disposables.Dispose();

        }
    }
}