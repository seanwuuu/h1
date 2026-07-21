using Application.Run.Operation.Device;
using HRT.Bcl.StateMachine;
using HRT.Bcl.StateMachine.Special;
using Application.Run.Operation.Sync;
using Hardware.ControlCard.Base;
using Hardware.Cylinder.Enum;
using Logger;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Application.Run.Operation.WorkFlow
{
    /// <summary>
    /// Operation 单脚本精简状态机（BCL StringSeqEventStateMachine2D：主态+子态，Loading → 多轮 Measure → Process 段 → UnLoading）。
    /// </summary>
    public sealed class OperationFsm : StringSeqEventStateMachine2D
    {
        private const int TableHomeConfirmTimeoutMs = 120000;
        private const int ProbeActuateTimeoutMs = 30000;
        private const int ProbeSampleDelayMs1 = 300;
        private const int ProbeSampleDelayMs2 = 500;
        /// <summary>转台到位后、探针伸出前的静置时间。</summary>
        private const int ProbeTableSettleMs = 500;
        private const int ProbeSampleStableTimeoutMs = 4000;
        private const int ProbeSampleStablePollMs = 100;
        private const int ProbeSampleStableRequiredHits = 3;
        private const double ProbeSampleStableToleranceUm = 50;
        private const int ProbeAngleMaxRetry = 1;
        private const int GeneralCleaningWaterTimeoutMs = 30000;
        private const int InventerFrequencyTimeoutMs = 30000;
        /// <summary>水路等待诊断快照最小间隔（禁止 Continue 每 tick 刷屏）。</summary>
        private const int WaterWaitSnapshotIntervalMs = 5000;
        private const string WaterWaitTargetHasWater = "有水";
        private const string WaterWaitTargetNoWater = "无水";

        private static readonly CylinderType[] ProbeCylinders =
        {
            CylinderType.HeightMeasurementProbe1_Sol,
            CylinderType.HeightMeasurementProbe2_Sol,
            CylinderType.HeightMeasurementProbe3_Sol,
            CylinderType.HeightMeasurementProbe4_Sol
        };

        /// <summary>Origin 等水前开阀：转台/面/主轴清洗 + 主控（不含吸盘浸润阀）。</summary>
        private static readonly CylinderType[] OriginCoolantValves =
        {
            CylinderType.TurntableCleaningValve_Sol,
            CylinderType.SurfaceCleaningValve_Sol,
            CylinderType.SpindleCleaningValve_Sol,
            CylinderType.MainControlValve_Sol
        };

        /// <summary>试跑停链进 UnLoading 前对称关闭的清洗阀（不含主控，Unload 会关）。</summary>
        private static readonly CylinderType[] OriginCleaningValvesToClose =
        {
            CylinderType.TurntableCleaningValve_Sol,
            CylinderType.SurfaceCleaningValve_Sol,
            CylinderType.SpindleCleaningValve_Sol,
            CylinderType.SuctionCupCleaningValve_Sol
        };

        /// <summary>R2+ 测高准备：顺序关闭的加工清洗阀（不含主控，主控在下一步关）。</summary>
        private static readonly CylinderType[] MeasurePrepValvesToClose =
        {
            CylinderType.TurntableCleaningValve_Sol,
            CylinderType.SurfaceCleaningValve_Sol,
            CylinderType.SpindleCleaningValve_Sol
        };

        /// <summary>2nd/3rd Grind 恢复：等水前开转台/面/主轴三清洗阀（不含浸润；主控由 Origin/Measure 开回/Dress 回位保留保证已开）。</summary>
        private static readonly CylinderType[] GrindResumeCoolantValves =
        {
            CylinderType.TurntableCleaningValve_Sol,
            CylinderType.SurfaceCleaningValve_Sol,
            CylinderType.SpindleCleaningValve_Sol
        };

        /// <summary>修刀段开阀：主控 + 修刀清洗（V1 两阀）。</summary>
        private static readonly CylinderType[] DressCoolantValves =
        {
            CylinderType.MainControlValve_Sol,
            CylinderType.DressingToolCleaningValve_Sol
        };

        /// <summary>修刀回位关阀：仅修刀清洗支路；主控保持开（Dress→Grind 连续工艺；VM DressStopCoolant 仍关主控）。</summary>
        private static readonly CylinderType[] DressRetractValves =
        {
            CylinderType.DressingToolCleaningValve_Sol
        };

        private const int DressCleaningWaterTimeoutMs = 30000;
        private const double DressPersistSystemWarnDeltaUm = 500;

        /// <summary>联调短路：各轮相对计划磨削量（μm），用于递推测厚。</summary>
        private const double DryRunGrindRemovalR1 = 85;
        private const double DryRunGrindRemovalR2 = 97;
        private const double DryRunGrindRemovalR3 = 8;

        private readonly OperationDevice _device;

        // Loading
        private bool _spindleStopStarted;
        private bool _tableHomed;
        private DateTime _tableHomePollStartedUtc;
        private bool _wheelMoved;
        private bool _dressMoved;
        private bool _ommMoved;
        private bool _vacuumStarted;

        // Loading / UnLoading OPC 握手
        private bool _plcEnsureReadyDone;
        private bool _plcRequestWritten;
        private bool _plcWaitStarted;
        private bool _plcTableMoveStarted;
        private bool _plcSpinOutWritten;
        private bool _plcTableReadyWritten;
        private int _plcVacActiveCh;
        private DateTime _plcVacServeStartedUtc;
        private DateTime _plcVacSnapshotUtc;
        private readonly bool[] _plcVacFinHigh = new bool[4];

        // Measure
        private bool _measurePhaseSent;
        private bool _measureOmmMoveSent;
        private bool _measureTableMoved;
        /// <summary>Measure 关/开主控阀已发令。</summary>
        private bool _measureMainValveSent;
        /// <summary>Measure 关主控后等无水已启动。</summary>
        private bool _measureWaterWaitStarted;
        private DateTime _measureWaterWaitStartUtc;
        /// <summary>Measure 等水停上次水路快照 UTC。</summary>
        private DateTime _measureWaterSnapshotUtc;
        /// <summary>SparkOut：Wheel 到 OMMPos/零点已发令（原 Measure R2+ 前置，已前移）。</summary>
        private bool _measureWheelOmmSent;
        /// <summary>Measure 除尘阀开/关已发令。</summary>
        private bool _measureDustSent;
        /// <summary>SparkOut：OMM 到位后停主轴已发令。</summary>
        private bool _processSparkOutSpindleStarted;
        /// <summary>R2+ 测高准备：关加工清洗阀下标。</summary>
        private int _measurePrepValveIndex;
        /// <summary>R2+ 测高准备：当前关阀已 BeginRetract。</summary>
        private bool _measurePrepValveSent;
        private bool _probeActuateStarted;
        private bool _probeExtend;
        private DateTime _probeActuateStartedUtc;
        /// <summary>探针伸出到位后的延时/稳定采样阶段。</summary>
        private bool _probeSampleDelayActive;
        private DateTime _probeSampleDelayStartUtc;
        private bool _probeSampleLogged300;
        private DateTime _probeSampleLastPollUtc;
        private int _probeStableHitCount;
        private ProbeAngleSample _probeLastStableCandidate;
        /// <summary>本角度索引（用于每角重置重试计数）。</summary>
        private int _probeLastSampleAngleIndex = -1;
        /// <summary>本角度已重试次数。</summary>
        private int _probeAngleRetryCount;
        /// <summary>采样失败后缩回探针以准备重试。</summary>
        private bool _probeRetryRetractPending;
        /// <summary>转台到位后静置，再发探针伸出。</summary>
        private bool _probeTableSettleActive;
        private DateTime _probeTableSettleStartUtc;
        /// <summary>本角度是否已完成转台到位后静置。</summary>
        private bool _probeTableSettleSatisfied;
        private readonly List<double> _lastAngleThicknesses = new List<double>(3);

        // Origin / Rapid / Safety
        /// <summary>Origin 内门降工作位已发令。</summary>
        private bool _originInnerDoorMoved;
        /// <summary>Origin 内门移动期间泵态边沿签名，避免 Continue 刷屏。</summary>
        private ulong _originInnerDoorPumpSig;
        /// <summary>Origin 清洗阀已发令到的下标（下一待开阀）。</summary>
        private int _originValveIndex;
        /// <summary>Origin 当前阀已 BeginExtend，等待 Poll。</summary>
        private bool _originValveCommandSent;
        /// <summary>Origin 水流量等待已启动。</summary>
        private bool _originWaterWaitStarted;
        private DateTime _originWaterWaitStartUtc;
        /// <summary>Origin 等水流量上次水路快照 UTC。</summary>
        private DateTime _originWaterSnapshotUtc;
        /// <summary>Origin 主轴正转已发令。</summary>
        private bool _originSpindleStarted;
        /// <summary>Rapid/Safety/Grind/SparkOut-Escape Wheel 绝对定位已发令。</summary>
        private bool _processWheelMoveSent;
        /// <summary>试跑停链关清洗阀下标（StopAfterSafety / StopAfterEscape 共用）。</summary>
        private int _safetyCloseValveIndex;
        private bool _safetyCloseValveSent;
        /// <summary>2nd/3rd Grind 恢复：三清洗阀已全部打开。</summary>
        private bool _grindResumeValvesComplete;
        /// <summary>2nd/3rd Grind 恢复：开阀下标。</summary>
        private int _grindResumeValveIndex;
        /// <summary>2nd/3rd Grind 恢复：当前开阀已 BeginExtend。</summary>
        private bool _grindResumeValveSent;
        /// <summary>2nd/3rd Grind 恢复：等水流量已启动。</summary>
        private bool _grindResumeWaterWaitStarted;
        private DateTime _grindResumeWaterWaitStartUtc;
        /// <summary>2nd/3rd 恢复冷却等水上次水路快照 UTC。</summary>
        private DateTime _grindResumeWaterSnapshotUtc;
        /// <summary>2nd/3rd Grind 恢复：水流量已到达。</summary>
        private bool _grindResumeWaterComplete;
        /// <summary>2nd/3rd Grind 恢复：主轴正转已发令。</summary>
        private bool _grindResumeSpindleStarted;
        /// <summary>SparkOut 计时已启动。</summary>
        private bool _processSparkOutTimerStarted;
        private DateTime _processSparkOutStartUtc;
        /// <summary>SparkOut 停转台已发令。</summary>
        private bool _processTableStopped;
        /// <summary>SparkOut 关转台清洗阀已发令。</summary>
        private bool _processSparkOutValveSent;
        /// <summary>SparkOut TableZero 已发令。</summary>
        private bool _processTableHomed;
        private DateTime _processTableHomePollStartedUtc;

        // Dress (2nd/3rd)
        private int _dressStage;
        private double _dressBaseZ;
        private double _dressApproachZ;
        private double _dressEndTouchZ;
        private bool _dressPreFlightDone;
        private bool _dressSpindleStarted;
        private bool _dressWheelMoveSent;
        /// <summary>Dress 独立试跑 B 流程：Wheel 已到允转位。</summary>
        private bool _dressWheelAllowRotateDone;
        private bool _dressTurnStarted;
        private bool _dressApproachMoveSent;
        private int _dressValveIndex;
        private bool _dressValveSent;
        private bool _dressValvesComplete;
        private bool _dressWaterWaitStarted;
        private DateTime _dressWaterWaitStartUtc;
        private DateTime _dressWaterSnapshotUtc;
        private bool _dressWaterComplete;
        private bool _dressFeedMoveSent;
        private bool _dressSparkOutStarted;
        private DateTime _dressSparkOutStartUtc;
        private int _dressRetractValveIndex;
        private bool _dressRetractValveSent;
        /// <summary>Dress 回位：关修刀阀后等修刀支路水停已启动。</summary>
        private bool _dressRetractWaterStopStarted;
        private DateTime _dressRetractWaterStopStartUtc;
        private DateTime _dressRetractWaterStopSnapshotUtc;
        /// <summary>Dress 回位：修刀清洗支路水停已确认。</summary>
        private bool _dressRetractWaterStopComplete;
        private bool _dressTurnStopSent;
        private bool _dressRetractDressSent;
        private bool _dressRetractWheelSent;
        /// <summary>Dress 进给 SparkOut 前：Dress 轴进给已到位。</summary>
        private bool _dressFeedDone;
        /// <summary>Dress 回位：Dress 轴回等待位已到位。</summary>
        private bool _dressRetractDressDone;
        /// <summary>Dress 回位：Wheel 轴回目标位已到位。</summary>
        private bool _dressRetractWheelDone;
        /// <summary>Dress 回位：Wheel 到位后停主轴已发令。</summary>
        private bool _dressRetractSpindleStopStarted;

        /// <summary>本片第 3 轮磨损 Wear4 是否已写入配方累计。</summary>
        private bool _wear4Persisted;

        /// <summary>StopAfterEscape：本轮 Escape 已完成 Wear4 判定（防关阀 Continue 重复判）。</summary>
        private bool _escapeWear4Judged;

        /// <summary>各段磨削重磨次数（下标 1=1st、2=2nd、3=3rd）。</summary>
        private readonly int[] _grindRetryCount = new int[4];

        /// <summary>待重磨磨削段（1/2/3）；0=无。RoundComplete 优先于 Dress。</summary>
        private int _pendingGrindRetryStage;

        // Unload
        private bool _vacuumStopStarted;
        private bool _unloadSpindleStopStarted;
        private bool _unloadWheelMoved;
        private bool _valveRetracted;
        /// <summary>UnLoading 关主控后内门升等待位已发令。</summary>
        private bool _unloadInnerDoorMoved;

        public OperationFsm(OperationDevice device)
        {
            _device = device ?? throw new ArgumentNullException(nameof(device));

            BuildStateTable();
            InitializeState();
        }

        private OperationPrm Prm => _device.Prm;

        /// <summary>跳过加工水路/内门/等水（台架或独立联调开关）。</summary>
        private bool SkipWaterPath =>
            Prm.IsHandwareDemoPlatForm || Prm.SkipProcessWaterAndInnerDoor;

        /// <summary>新开关或台架：跳过真探针采样。</summary>
        private bool SkipProbeSamples =>
            Prm.SkipVacuumProbeMeasure || Prm.IsHandwareDemoPlatForm;

        /// <summary>联调：屏蔽位点门禁与探针片厚样本门禁（探针仍真实伸降；真空不跳过）。</summary>
        private bool BypassMeasureDressGates =>
            Prm.BypassMeasureDressGates
            && !Prm.SkipVacuumProbeMeasure
            && !Prm.IsHandwareDemoPlatForm;

        /// <summary>联调：空跑不磨片时 Wear2/3/4 按 0 记账，跳过磨削及格与 TouchZ/砂轮写盘。</summary>
        private bool BypassGrindPassGate =>
            Prm.BypassGrindPassGate && !Prm.IsHandwareDemoPlatForm;

        private bool SkipVacuum =>
            Prm.SkipVacuumProbeMeasure
            || Prm.IsHandwareDemoPlatForm;

        /// <summary>演示台架：跳过砂轮/主轴/转台/OMM 等真运动。</summary>
        private bool SkipDemoMotion => Prm.IsHandwareDemoPlatForm;

        /// <summary>预分配/Wear 用配方厚度（OriginThick 或 R2+ 公式），非实测 batch。</summary>
        private bool UseOriginThickShortcut =>
            Prm.SkipVacuumProbeMeasure
            || Prm.UseRecipeThicknessForProcess
            || BypassMeasureDressGates;

        /// <summary>探头真实伸降采样，但片厚不参与工艺（仅 log）。</summary>
        private bool ProbeActuateWithoutProcessGate =>
            Prm.UseRecipeThicknessForProcess
            && !Prm.SkipVacuumProbeMeasure
            && !Prm.IsHandwareDemoPlatForm;

        /// <summary>探针真实动作，但跳过稳定采样/片厚校验门禁（含联调开关与配方厚度模式）。</summary>
        private bool BypassProbeThicknessGates =>
            ProbeActuateWithoutProcessGate || BypassMeasureDressGates;

        /// <summary>位点非法时：Bypass 则 Warning 放行，否则 FailChain。</summary>
        private FsmReturnCode? FailIfInvalidPosition(bool valid, string bypassStep, string failMessage)
        {
            if (valid)
                return null;
            if (BypassMeasureDressGates)
            {
                Logs.LogWarning($"[OperationFsm] 已屏蔽位点门禁 {bypassStep}: {failMessage}");
                return null;
            }

            return FailChain(failMessage);
        }

        /// <summary>联调屏蔽磨削及格时 Wear/dT 按 0；否则返回原值。非零时打 Warning 含计算值。</summary>
        private double EffectiveWearForProcess(double computedWear, string label)
        {
            if (!BypassGrindPassGate)
                return computedWear;

            if (Math.Abs(computedWear) > double.Epsilon)
            {
                Logs.LogWarning(
                    $"[磨削及格] 联调屏蔽 Wear 记账 {label}: 计算值={computedWear:F1} 按 0 处理");
            }

            return 0;
        }

        /// <summary>SkipWaterPath 跳过时打 Info（区分台架与联调开关）。</summary>
        private void LogSkipWaterPath(string detail)
        {
            if (Prm.IsHandwareDemoPlatForm)
                Logs.LogInfo($"[OperationFsm] 台架 {detail}");
            else
                Logs.LogInfo($"[OperationFsm] 联调：跳过加工水路/内门 {detail}（SkipProcessWaterAndInnerDoor）");
        }

        private void BuildStateTable()
        {
            Add("Loading", "刷新参数", OnInit);
            Add("Loading", "开始测试",  OnStartTest);

            #region Loading
            Add("Loading", "停止主轴", Load_StopSpindle);
            Add("Loading", "Wheel等待位", Load_MoveWheelWait);
            Add("Loading", "Dress等待位", Load_MoveDressWait);
            Add("Loading", "OMM等待位", Load_MoveOmmWait);
            Add("Loading", "PLC就绪", Load_PlcEnsureReady);
            Add("Loading", "上料请求", Load_PlcSendLoadingRequest);
            Add("Loading", "等转台请求", Load_PlcWaitSpinRequest);
            Add("Loading", "转台旋转通知", Load_PlcSpinTable);
            Add("Loading", "等上料就绪", Load_PlcWaitLoadingReady);
            Add("Loading", "转台上料角", Load_PlcMoveLoadAngle);
            Add("Loading", "OPC建真空", Load_PlcServeVacuumOn);
            Add("Loading", "等上料完成", Load_PlcWaitLoadingComplete);
            Add("Loading", "转台回零", Load_HomeTable);
            Add("Loading", "完成", Load_Complete);
            #endregion

            RegisterMeasureRound("1stMeasure", 1);

            #region Origin / Rapid / Safety
            Add("Origin", "内门降到工作位", Origin_LowerInnerDoor);
            Add("Origin", "开清洗与主控阀", Origin_OpenCoolantValves);
            Add("Origin", "等水流量", Origin_WaitWaterFlow);
            Add("Origin", "主轴正转", Origin_SpindleRun);
            Add("Origin", "转台连续转", Origin_TableContinue);
            Add("Origin", "完成", _ => Goto("Rapid", "Wheel到RapidZ"));

            Add("Rapid", "Wheel到RapidZ", Rapid_MoveWheel);
            Add("Rapid", "完成", _ => Goto("Safety", "Wheel到SafetyZ"));

            Add("Safety", "Wheel到SafetyZ", Safety_MoveWheel);
            Add("Safety", "完成", Safety_Complete);
            #endregion

            Add("1stGrind", "恢复加工冷却", _ => Process_RestoreGrindCoolant(1));
            Add("1stGrind", "改速", _ => Process_ChangeSpeed(1));
            Add("1stGrind", "Rapid", _ => Process_ApproachRapid(1));
            Add("1stGrind", "Safety", _ => Process_ApproachSafety(1));
            Add("1stGrind", "Wheel进给FirstZ", _ => Process_GrindFeed(1));
            Add("1stGrind", "完成", _ => Goto("1stSparkOut", "计时"));

            RegisterSparkOutSegment("1stSparkOut", 1);
            RegisterMeasureRound("2ndMeasure", 2);
            RegisterDressSegment("2ndDress", 2);
            RegisterGrindWithApproach("2ndGrind", 2);
            RegisterSparkOutSegment("2ndSparkOut", 2);

            RegisterMeasureRound("3rdMeasure", 3);
            RegisterDressSegment("3rdDress", 3);
            RegisterGrindWithApproach("3rdGrind", 3);
            RegisterSparkOutSegment("3rdSparkOut", 3);
            RegisterMeasureRound("4thMeasure", 4);

            #region UnLoading
            Add("UnLoading", "停止主轴", Unload_StopSpindle);
            Add("UnLoading", "Wheel等待位", Unload_MoveWheelWait);
            Add("UnLoading", "主控阀关闭", Unload_CloseMainValve);
            Add("UnLoading", "内门升等待位", Unload_RaiseInnerDoor);
            Add("UnLoading", "PLC就绪", Unload_PlcEnsureReady);
            Add("UnLoading", "下料请求", Unload_PlcSendUnloadingRequest);
            Add("UnLoading", "等转台请求", Unload_PlcWaitSpinRequest);
            Add("UnLoading", "转台旋转通知", Unload_PlcSpinTable);
            Add("UnLoading", "等下料就绪", Unload_PlcWaitUnloadingReady);
            Add("UnLoading", "转台下料角", Unload_PlcMoveUnloadAngle);
            Add("UnLoading", "OPC破真空", Unload_PlcServeVacuumOff);
            Add("UnLoading", "等下料完成", Unload_PlcWaitUnloadingComplete);
            Add("UnLoading", "破真空收尾", Unload_VacuumStop);
            Add("UnLoading", "完成", _ => Goto("结束", "退出"));
            #endregion

            Add("结束", "退出", OnEnd);
        }

        private void RegisterMeasureRound(string mainState, int round)
        {
            Add(mainState, "轮次准备", _ => BeginMeasureRound(round));
            if (round >= 2)
            {
                // 停主轴 / Wheel→OMMPos 已前移到 SparkOut（Escape 后）
                Add(mainState, "关加工清洗阀", MeasurePrep_CloseGrindValves);
            }
            Add(mainState, "关主控阀", Measure_CloseMainValve);
            Add(mainState, "等水停", Measure_WaitWaterStopped);
            Add(mainState, "测高气缸开门", Measure_CylinderOpenDoor);
            Add(mainState, "开除尘阀", Measure_DustOn);
            Add(mainState, "测高轴到开阀测量位", Measure_MoveToDetectPos);
            Add(mainState, "转台到壹号正角度", _ => Measure_TurnTable(0));
            Add(mainState, "探头开阀(壹号正角度)", _ => Measure_OpenValveSample(0));
            Add(mainState, "探头关阀(壹号正角度)", _ => Measure_CloseValve(0));
            Add(mainState, "转台到壹号负角度", _ => Measure_TurnTable(1));
            Add(mainState, "探头开阀(壹号负角度)", _ => Measure_OpenValveSample(1));
            Add(mainState, "探头关阀(壹号负角度)", _ => Measure_CloseValve(1));
            Add(mainState, "转台到贰号正角度", _ => Measure_TurnTable(2));
            Add(mainState, "探头开阀(贰号正角度)", _ => Measure_OpenValveSample(2));
            Add(mainState, "探头关阀(贰号正角度)", _ => Measure_CloseValve(2));
            Add(mainState, "转台到贰号负角度", _ => Measure_TurnTable(3));
            Add(mainState, "探头开阀(贰号负角度)", _ => Measure_OpenValveSample(3));
            Add(mainState, "探头关阀(贰号负角度)", _ => Measure_CloseValve(3));
            Add(mainState, "转台到叁号正角度", _ => Measure_TurnTable(4));
            Add(mainState, "探头开阀(叁号正角度)", _ => Measure_OpenValveSample(4));
            Add(mainState, "探头关阀(叁号正角度)", _ => Measure_CloseValve(4));
            Add(mainState, "转台到叁号负角度", _ => Measure_TurnTable(5));
            Add(mainState, "探头开阀(叁号负角度)", _ => Measure_OpenValveSample(5));
            Add(mainState, "探头关阀(叁号负角度)", _ => Measure_CloseValve(5));
            Add(mainState, "测高数据处理", Measure_ProcessData);
            Add(mainState, "关除尘阀", Measure_DustOff);
            Add(mainState, "测高轴回等待位", Measure_MoveOmmWait);
            Add(mainState, "开回主控阀", Measure_OpenMainValve);
            Add(mainState, "测高气缸关门", Measure_CylinderCloseDoor);
            Add(mainState, "轮次结束", _ => Measure_RoundComplete(round));
        }

        /// <summary>2nd/3rd Grind：恢复冷却 → 改速 → Rapid → Safety → 进给 → Goto 对应 SparkOut。1st 重磨复用同构子态。</summary>
        private void RegisterGrindWithApproach(string mainState, int stage)
        {
            Add(mainState, "恢复加工冷却", _ => Process_RestoreGrindCoolant(stage));
            Add(mainState, "改速", _ => Process_ChangeSpeed(stage));
            Add(mainState, "Rapid", _ => Process_ApproachRapid(stage));
            Add(mainState, "Safety", _ => Process_ApproachSafety(stage));
            Add(mainState, "进给", _ => Process_GrindFeed(stage));
            Add(mainState, "完成", _ => Grind_Complete(stage));
        }

        /// <summary>SparkOut：计时 → Escape(GrindZ−EscapeCutDis) → Wheel→OMMPos → 停转台/停主轴/关转台清洗阀/TableZero → 完成。</summary>
        private void RegisterSparkOutSegment(string mainState, int stage)
        {
            Add(mainState, "计时", _ => Process_SparkOutTimer(stage));
            Add(mainState, "Escape退刀", _ => Process_SparkOutEscape(stage));
            Add(mainState, "Wheel到OMMPos", Process_SparkOutMoveWheelOmmPos);
            Add(mainState, "停转台", Process_SparkOutStopTable);
            Add(mainState, "停主轴", Process_SparkOutStopSpindle);
            Add(mainState, "关转台清洗阀", Process_SparkOutCloseValve);
            Add(mainState, "TableZero", Process_SparkOutTableZero);
            Add(mainState, "完成", _ => SparkOut_Complete(stage));
        }

        /// <summary>2nd/3rd Grind 段末：Goto 对应 SparkOut 首子态。</summary>
        private FsmReturnCode Grind_Complete(int stage)
        {
            if (stage == 2)
                return Goto("2ndSparkOut", "计时");
            if (stage == 3)
                return Goto("3rdSparkOut", "计时");
            return FailChain($"Grind 未知 stage={stage}");
        }

        /// <summary>SparkOut 段末：1st/2nd→对应 Measure；3rd→4thMeasure 或 StopAfterEscape 试跑下料。</summary>
        private FsmReturnCode SparkOut_Complete(int stage)
        {
            if (stage == 1)
                return Goto("2ndMeasure", "轮次准备");
            if (stage == 2)
                return Goto("3rdMeasure", "轮次准备");
            if (stage == 3)
                return SparkOut3_CompleteOrStopAfterEscape();
            return FailChain($"SparkOut 未知 stage={stage}");
        }

        /// <summary>2nd/3rd Dress：准备 → 接近 → 开阀等水 → 进给SparkOut → 回位 → Grind。</summary>
        private void RegisterDressSegment(string mainState, int stage)
        {
            Add(mainState, "准备", _ => Process_DressPrepare(stage));
            Add(mainState, "Dress接近", _ => Process_DressApproach(stage));
            Add(mainState, "开阀等水", _ => Process_DressCoolant(stage));
            Add(mainState, "进给SparkOut", _ => Process_DressFeedSparkOut(stage));
            Add(mainState, "回位", _ => Process_DressRetract(stage));
        }

        private const string FirstMainState = "Loading";
        private const string FirstSubState = "刷新参数";

        /// <summary>复位相位标志与 Sync，并回到状态表首步（显式 InitializeState 重绑 Current）。</summary>
        public override void Reset()
        {
            Logs.LogInfo($"[OperationFsm] Reset 前 {CurrentMainState}.{CurrentState}");
            ClearAllPhaseFlags();
            _device.InverterSync.Reset();
            _device.VacuumSync.Reset();
            _device.Motion.Reset();
            _device.CylinderSync.Reset();
            base.Reset();

            IsEnabled = true;
            InitializeState(FirstMainState, FirstSubState);
            LogBindingGate("Reset后");
        }

        /// <summary>Dress 独立试跑：清相位与 Sync 后直接进入 2nd/3rdDress 准备步（不经 Loading）。</summary>
        public void ArmDressOnlyTrial(int stage)
        {
            ClearAllPhaseFlags();
            _device.InverterSync.Reset();
            _device.VacuumSync.Reset();
            _device.Motion.Reset();
            _device.CylinderSync.Reset();

            var mainState = stage == 3 ? "3rdDress" : "2ndDress";
            IsEnabled = true;
            InitializeState(mainState, "准备");
            Logs.LogInfo(
                $"[OperationFsm] Dress 独立试跑 stage={stage} → {mainState}.准备（B：允转位→主轴→Dress位，跳过开阀等水）");
        }

        /// <summary>BCL 暂停回调：记录当前主/子态。</summary>
        public override void OnPause()
        {
            Logs.LogInfo($"[OperationFsm] 暂停 at {CurrentMainState}.{CurrentState}");
            base.OnPause();
        }

        /// <summary>BCL 继续回调：记录当前主/子态。</summary>
        public override void OnResume()
        {
            Logs.LogInfo($"[OperationFsm] 继续 at {CurrentMainState}.{CurrentState}");
            base.OnResume();
        }

        /// <summary>绑定门禁：IsEnabled / IsDangling / ContainsKey / StateProc / EventName。</summary>
        public void LogBindingGate(string phase)
        {
            var hasKey = ContainsKey(FirstMainState, FirstSubState);
            var hasProc = false;
            try
            {
                var item = GetEventStateItem(FirstMainState, FirstSubState);
                hasProc = item != null && item.StateProc != null;
            }
            catch (Exception ex)
            {
                Logs.LogWarning($"[OperationFsm] {phase} GetEventStateItem 异常: {ex.Message}");
            }

            Logs.LogInfo(
                $"[OperationFsm] 绑定门禁 {phase}: " +
                $"FSM={CurrentMainState}.{CurrentState} event={EventName} " +
                $"IsEnabled={IsEnabled} Fsm.IsRunning={IsRunning} IsCanRun={IsCanRun} " +
                $"IsDangling={IsDangling} " +
                $"ContainsKey={hasKey} StateProc={(hasProc ? "有" : "无")}");
        }

        private void ClearAllPhaseFlags()
        {
            _spindleStopStarted = _tableHomed = _wheelMoved = _dressMoved = _ommMoved = _vacuumStarted = false;
            ClearPlcHandshakePhaseFlags();
            _measurePhaseSent = _measureOmmMoveSent = _measureTableMoved = _probeActuateStarted = false;
            _measureMainValveSent = _measureWaterWaitStarted = _measureWheelOmmSent = _measureDustSent = false;
            _measurePrepValveIndex = 0;
            _measurePrepValveSent = false;
            _vacuumStopStarted = _unloadSpindleStopStarted = _unloadWheelMoved = _valveRetracted = false;
            _unloadInnerDoorMoved = false;
            _originInnerDoorMoved = false;
            _originInnerDoorPumpSig = 0;
            _originValveIndex = 0;
            _originValveCommandSent = false;
            _originWaterWaitStarted = false;
            _originSpindleStarted = false;
            _processWheelMoveSent = false;
            _safetyCloseValveIndex = 0;
            _safetyCloseValveSent = false;
            _grindResumeValvesComplete = false;
            _grindResumeValveIndex = 0;
            _grindResumeValveSent = false;
            _grindResumeWaterWaitStarted = false;
            _grindResumeWaterComplete = false;
            _grindResumeSpindleStarted = false;
            _processSparkOutTimerStarted = false;
            _processTableStopped = false;
            _processSparkOutSpindleStarted = false;
            _processSparkOutValveSent = false;
            _processTableHomed = false;
            ResetDressPhaseFlags();
        }

        private void ResetDressPhaseFlags()
        {
            _dressStage = 0;
            _dressBaseZ = _dressApproachZ = _dressEndTouchZ = 0;
            _dressPreFlightDone = false;
            _dressSpindleStarted = false;
            _dressWheelMoveSent = false;
            _dressWheelAllowRotateDone = false;
            _dressTurnStarted = false;
            _dressApproachMoveSent = false;
            _dressValveIndex = 0;
            _dressValveSent = false;
            _dressValvesComplete = false;
            _dressWaterWaitStarted = false;
            _dressWaterComplete = false;
            _dressWaterSnapshotUtc = default;
            _dressFeedMoveSent = false;
            _dressFeedDone = false;
            _dressSparkOutStarted = false;
            _dressRetractValveIndex = 0;
            _dressRetractValveSent = false;
            _dressRetractWaterStopStarted = false;
            _dressRetractWaterStopStartUtc = default;
            _dressRetractWaterStopSnapshotUtc = default;
            _dressRetractWaterStopComplete = false;
            _dressTurnStopSent = false;
            _dressRetractDressSent = false;
            _dressRetractWheelSent = false;
            _dressRetractDressDone = false;
            _dressRetractWheelDone = false;
            _dressRetractSpindleStopStarted = false;
        }

        #region 初始化 / 结束

        private FsmReturnCode OnInit(object arg)
        {
            Logs.LogInfo(
                $"[OperationFsm] OnInit 进入 SkipVacProbeMeas={Prm.SkipVacuumProbeMeasure} " +
                $"RecipeThickProc={Prm.UseRecipeThicknessForProcess} " +
                $"HandwareDemo={Prm.IsHandwareDemoPlatForm} DryRun={Prm.IsDryRun} " +
                $"SkipVacuum={SkipVacuum} SkipProbe={SkipProbeSamples} OriginThickShortcut={UseOriginThickShortcut} " +
                $"ProbeActuateOnly={ProbeActuateWithoutProcessGate} BypassMeasureDressGates={BypassMeasureDressGates} " +
                $"BypassGrindPassGate={BypassGrindPassGate} " +
                $"BypassProbeThickGates={BypassProbeThicknessGates} SkipWaterPath={SkipWaterPath}");
            _device.RefreshPrmFromConfig();
            _device.MeasureContext.ResetAllocation();
            _wear4Persisted = false;
            _escapeWear4Judged = false;
            _pendingGrindRetryStage = 0;
            Array.Clear(_grindRetryCount, 0, _grindRetryCount.Length);
            ClearAllPhaseFlags();
            Logs.LogInfo("[OperationFsm] 初始化");
            return FsmReturnCode.Next;
        }

        private FsmReturnCode OnStartTest(object arg)
        {
            Logs.LogInfo("[OperationFsm] 开始测试");
            return FsmReturnCode.Next;
        }

        /// <summary>主链结束：打日志后 Fail 退出 AutoTaskLoop。</summary>
        private FsmReturnCode OnEnd(object arg)
        {
            if (Prm.DressOnlyTrial)
            {
                var chainHint = Prm.DressOnlyTrialChain23 ? "2nd+3rd" : "Dress";
                Logs.LogInfo($"[OperationFsm] Dress 独立试跑（{chainHint}）完成，主链终止（未进 Grind）");
            }
            else if (Prm.StopAfterLoading)
                Logs.LogInfo("[OperationFsm] Loading 独立试跑完成，主链终止（不进入 Measure）");
            else if (Prm.StopAfter1stMeasure)
                Logs.LogInfo("[OperationFsm] 1stMeasure 试跑完成，主链终止（未进入 Origin）");
            else if (Prm.StopAfterSafety)
                Logs.LogInfo("[OperationFsm] Safety 试跑完成，主链终止（未进 Grind）");
            else if (Prm.StopAfterEscape)
                Logs.LogInfo("[OperationFsm] Escape 试跑完成，主链终止（未进 4thMeasure）");
            else
                Logs.LogInfo("[OperationFsm] 主链结束");
            Logs.LogInfo($"[OperationFsm] OnEnd → Error 停链 at {CurrentMainState}.{CurrentState}");
            return FsmReturnCode.Error;
        }

        #endregion

        #region Loading

        /// <summary>Loading 完成：独立试跑则 Goto 结束，否则进入 1stMeasure。</summary>
        private FsmReturnCode Load_Complete(object arg)
        {
            if (Prm.StopAfterLoading)
                return Goto("结束", "退出");
            return Goto("1stMeasure", "轮次准备");
        }

        private FsmReturnCode Load_StopSpindle(object arg)
        {
            if (!_spindleStopStarted)
            {
                Logs.LogInfo("[OperationFsm] Loading 停止主轴");
                if (!_device.InverterSync.BeginFreeStop(waitStopped: true))
                    return FailChain("Loading 停止主轴失败");
                _spindleStopStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.InverterSync.PollStopped(out var timedOut))
            {
                if (timedOut)
                    return FailChain("Loading 停主轴超时");
                return FsmReturnCode.Continue;
            }

            _spindleStopStarted = false;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Load_HomeTable(object arg)
        {
            if (!_tableHomed)
            {
                Logs.LogInfo("[OperationFsm] Loading 转台回零");
                if (!_device.ControlCard.MoveToZeroAsync(AxisType.Table).GetAwaiter().GetResult())
                    return FailChain("Loading 转台回零失败");
                _tableHomed = true;
                _tableHomePollStartedUtc = DateTime.UtcNow;
                return FsmReturnCode.Continue;
            }

            if (_device.ControlCard.GetMachinbeState(AxisType.Table) != 4)
            {
                if ((DateTime.UtcNow - _tableHomePollStartedUtc).TotalMilliseconds > TableHomeConfirmTimeoutMs)
                {
                    _tableHomed = false;
                    return FailChain("Loading 转台回零状态确认超时");
                }
                return FsmReturnCode.Continue;
            }

            _tableHomed = false;
            return FsmReturnCode.Next;
        }

        /// <summary>Wheel 回等待位：速度取轴卡 RunSpeed（μm/s）。</summary>
        private FsmReturnCode Load_MoveWheelWait(object arg)
        {
            var speed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Wheel]?.RunSpeed ?? 0;
            var pos = _device.SystemConfigManager.WheelAxisParams.等待位;
            return Load_MoveAxis(AxisType.Wheel, pos, speed, ref _wheelMoved);
        }

        private FsmReturnCode Load_MoveDressWait(object arg)
        {
            var speed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Dress]?.RunSpeed ?? 0;
            var pos = _device.SystemConfigManager.DressAxisParams.等待位;
            return Load_MoveAxis(AxisType.Dress, pos, speed, ref _dressMoved);
        }

        private FsmReturnCode Load_MoveOmmWait(object arg)
        {
            var speed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.OMM]?.RunSpeed ?? 0;
            var pos = _device.SystemConfigManager.OMMAxisParams.等待位;
            return Load_MoveAxis(AxisType.OMM, pos, speed, ref _ommMoved);
        }

        private void ClearPlcHandshakePhaseFlags()
        {
            _plcEnsureReadyDone = _plcRequestWritten = _plcWaitStarted = false;
            _plcTableMoveStarted = _plcSpinOutWritten = _plcTableReadyWritten = false;
            _plcVacActiveCh = 0;
            _plcVacServeStartedUtc = DateTime.MinValue;
            _plcVacSnapshotUtc = DateTime.MinValue;
            for (var i = 0; i < _plcVacFinHigh.Length; i++)
                _plcVacFinHigh[i] = false;
        }

        /// <summary>非 Table 轴发令前检查 DI32；不安全则 Fail。</summary>
        private FsmReturnCode? FailIfNonTableAxisUnsafe(AxisType axis, string step)
        {
            if (axis == AxisType.Table)
                return null;
            if (SkipDemoMotion)
                return null;
            if (_device.PlcHandler.IsTransferSafe)
                return null;
            return FailChain(
                $"{step} DI32不安全禁止{axis} DI32={_device.ControlCard.IOEntity[DI.HandlerTransferSafetyDetection].Value}");
        }

        private FsmReturnCode Load_MoveAxis(AxisType axis, double pos, double speed, ref bool phaseFlag)
        {
            if (!phaseFlag)
            {
                var gate = FailIfNonTableAxisUnsafe(axis, "Loading");
                if (gate.HasValue)
                    return gate.Value;

                Logs.LogInfo($"[OperationFsm] Loading {axis} 等待位");
                if (!_device.Motion.BeginMoveAbsolute(axis, pos, speed))
                    return FailChain($"Loading {axis} 移动命令失败");
                phaseFlag = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    phaseFlag = false;
                    return FailMotionChain($"Loading {axis} 移动失败");
                }
                return FsmReturnCode.Continue;
            }

            phaseFlag = false;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Load_PlcEnsureReady(object arg)
        {
            if (_plcEnsureReadyDone)
                return FsmReturnCode.Next;
            if (!_device.PlcHandler.EnsureReady())
                return FailChain("Loading PLC就绪失败: " + _device.PlcHandler.FailReason);
            _plcEnsureReadyDone = true;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Load_PlcSendLoadingRequest(object arg)
        {
            if (_plcRequestWritten)
                return FsmReturnCode.Next;
            if (!_device.PlcHandler.WriteOut(OperationSyncPlcHandler.Names.OutLoadingRequest, true))
                return FailChain("Loading 上料请求写OUT失败: " + _device.PlcHandler.FailReason);
            _plcRequestWritten = true;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Load_PlcWaitSpinRequest(object arg)
        {
            if (!_plcWaitStarted)
            {
                _device.PlcHandler.BeginWaitInTrue(OperationSyncPlcHandler.Names.InSpinTable);
                _plcWaitStarted = true;
                return FsmReturnCode.Continue;
            }

            if (_device.PlcHandler.HasFailed)
            {
                _plcWaitStarted = false;
                return FailChain("Loading 等转台请求失败: " + _device.PlcHandler.FailReason);
            }

            if (!_device.PlcHandler.PollWaitInTrue())
                return FsmReturnCode.Continue;

            _plcWaitStarted = false;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Load_PlcSpinTable(object arg)
        {
            var target = Prm.Recipe?.HandlerLoadingPositionDeg ?? 24.68;
            var speed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Table]?.RunSpeed ?? 10;

            if (!_plcTableMoveStarted)
            {
                Logs.LogInfo($"[OperationFsm] Loading 转台旋转(上料角) target={target:F3}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Table, target, speed))
                    return FailChain("Loading 转台旋转发令失败");
                _plcTableMoveStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _plcTableMoveStarted = false;
                    return FailMotionChain("Loading 转台旋转超时");
                }
                return FsmReturnCode.Continue;
            }

            _plcTableMoveStarted = false;
            if (!_plcSpinOutWritten)
            {
                if (!_device.PlcHandler.WriteOut(OperationSyncPlcHandler.Names.OutSpinTable, true))
                    return FailChain("Loading 写SpinTable失败: " + _device.PlcHandler.FailReason);
                _plcSpinOutWritten = true;
            }

            return FsmReturnCode.Next;
        }

        private FsmReturnCode Load_PlcWaitLoadingReady(object arg)
        {
            if (!_plcWaitStarted)
            {
                _device.PlcHandler.BeginWaitInTrue(OperationSyncPlcHandler.Names.InLoadingReady);
                _plcWaitStarted = true;
                return FsmReturnCode.Continue;
            }

            if (_device.PlcHandler.HasFailed)
            {
                _plcWaitStarted = false;
                return FailChain("Loading 等上料就绪失败: " + _device.PlcHandler.FailReason);
            }

            if (!_device.PlcHandler.PollWaitInTrue())
                return FsmReturnCode.Continue;

            _plcWaitStarted = false;
            // 矩阵：下一 IN(LoadingReady) 清 SpinTable
            if (!_device.PlcHandler.WriteOut(OperationSyncPlcHandler.Names.OutSpinTable, false))
                return FailChain("Loading 清SpinTable失败: " + _device.PlcHandler.FailReason);
            _plcSpinOutWritten = false;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Load_PlcMoveLoadAngle(object arg)
        {
            var target = Prm.Recipe?.HandlerLoadingPositionDeg ?? 24.68;
            var speed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Table]?.RunSpeed ?? 10;

            if (!_plcTableMoveStarted)
            {
                Logs.LogInfo($"[OperationFsm] Loading 转台上料角 target={target:F3}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Table, target, speed))
                    return FailChain("Loading 转台上料角发令失败");
                _plcTableMoveStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _plcTableMoveStarted = false;
                    return FailMotionChain("Loading 转台上料角超时");
                }
                return FsmReturnCode.Continue;
            }

            _plcTableMoveStarted = false;
            if (!_plcTableReadyWritten)
            {
                if (!_device.PlcHandler.WriteOut(OperationSyncPlcHandler.Names.OutTableReady, true))
                    return FailChain("Loading 写TableReady失败: " + _device.PlcHandler.FailReason);
                _plcTableReadyWritten = true;
            }

            return FsmReturnCode.Next;
        }

        private FsmReturnCode Load_PlcServeVacuumOn(object arg)
        {
            if (_plcVacServeStartedUtc == DateTime.MinValue)
            {
                _plcVacServeStartedUtc = DateTime.UtcNow;
                _plcVacActiveCh = 0;
                for (var i = 0; i < _plcVacFinHigh.Length; i++)
                    _plcVacFinHigh[i] = false;
                Logs.LogInfo("[OperationFsm] Loading OPC建真空服务开始");
            }

            if (!_device.PlcHandler.TryReadIn(OperationSyncPlcHandler.Names.InLoadingComplete, out var loadDone))
                return FailChain("Loading 读LoadingComplete失败: " + _device.PlcHandler.FailReason);

            if (_plcVacActiveCh > 0)
            {
                if (_device.VacuumSync.HasFailed)
                    return FailChain("Loading OPC建真空失败: " + _device.VacuumSync.FailReason);

                if (!_device.VacuumSync.PollComplete())
                    return FsmReturnCode.Continue;

                OperationSyncPlcHandler.GetVacuumOnNames(_plcVacActiveCh, out _, out var outFin);
                if (!_device.PlcHandler.WriteOut(outFin, true))
                    return FailChain("Loading 写VacuumOnFinished失败: " + _device.PlcHandler.FailReason);
                _plcVacFinHigh[_plcVacActiveCh] = true;
                _plcVacActiveCh = 0;
            }

            for (var ch = 1; ch <= 3; ch++)
            {
                OperationSyncPlcHandler.GetVacuumOnNames(ch, out var inName, out var outFin);
                if (!_device.PlcHandler.TryReadIn(inName, out var req))
                    return FailChain("Loading 读真空请求失败: " + _device.PlcHandler.FailReason);

                if (!req && _plcVacFinHigh[ch])
                {
                    if (!_device.PlcHandler.WriteOut(outFin, false))
                        return FailChain("Loading 清VacuumOnFinished失败: " + _device.PlcHandler.FailReason);
                    _plcVacFinHigh[ch] = false;
                }

                if (req && _plcVacActiveCh == 0 && !_plcVacFinHigh[ch])
                {
                    // 矩阵：真空请求到来时可清 TableReady
                    if (_plcTableReadyWritten)
                    {
                        _device.PlcHandler.WriteOut(OperationSyncPlcHandler.Names.OutTableReady, false);
                        _plcTableReadyWritten = false;
                    }

                    if (SkipVacuum)
                    {
                        Logs.LogInfo($"[OperationFsm] Loading 跳过真建真空 ch={ch}，直接 Finished");
                        if (!_device.PlcHandler.WriteOut(outFin, true))
                            return FailChain("Loading 写VacuumOnFinished失败: " + _device.PlcHandler.FailReason);
                        _plcVacFinHigh[ch] = true;
                    }
                    else
                    {
                        if (!_device.VacuumSync.BeginBuildChannel(ch))
                            return FailChain("Loading BeginBuildChannel失败: " + _device.VacuumSync.FailReason);
                        _plcVacActiveCh = ch;
                        return FsmReturnCode.Continue;
                    }
                }
            }

            if (loadDone && _plcVacActiveCh == 0)
            {
                _plcVacServeStartedUtc = DateTime.MinValue;
                Logs.LogInfo("[OperationFsm] Loading OPC建真空服务结束(已见LoadingComplete)");
                return FsmReturnCode.Next;
            }

            var elapsed = (DateTime.UtcNow - _plcVacServeStartedUtc).TotalMilliseconds;
            if (elapsed >= OperationSyncPlcHandler.HandshakeTimeoutMs)
                return FailChain($"Loading OPC建真空服务超时 elapsedMs={(int)elapsed}");

            if (_plcVacSnapshotUtc == DateTime.MinValue ||
                (DateTime.UtcNow - _plcVacSnapshotUtc).TotalMilliseconds >= 5000)
            {
                _plcVacSnapshotUtc = DateTime.UtcNow;
                Logs.LogInfo($"[OperationFsm] Loading OPC建真空服务中 elapsedMs={(int)elapsed} activeCh={_plcVacActiveCh}");
            }

            return FsmReturnCode.Continue;
        }

        private FsmReturnCode Load_PlcWaitLoadingComplete(object arg)
        {
            if (!_plcWaitStarted)
            {
                // Serve 步可能已见到 Complete；再确认一次
                if (_device.PlcHandler.TryReadIn(OperationSyncPlcHandler.Names.InLoadingComplete, out var done) && done)
                {
                    if (!_device.PlcHandler.ClearLoadingHandshakeOuts())
                        return FailChain("Loading 清握手OUT失败: " + _device.PlcHandler.FailReason);
                    return FsmReturnCode.Next;
                }

                _device.PlcHandler.BeginWaitInTrue(OperationSyncPlcHandler.Names.InLoadingComplete);
                _plcWaitStarted = true;
                return FsmReturnCode.Continue;
            }

            if (_device.PlcHandler.HasFailed)
            {
                _plcWaitStarted = false;
                return FailChain("Loading 等上料完成失败: " + _device.PlcHandler.FailReason);
            }

            if (!_device.PlcHandler.PollWaitInTrue())
                return FsmReturnCode.Continue;

            _plcWaitStarted = false;
            if (!_device.PlcHandler.ClearLoadingHandshakeOuts())
                return FailChain("Loading 清握手OUT失败: " + _device.PlcHandler.FailReason);
            return FsmReturnCode.Next;
        }

        #endregion

        #region Measure

        /// <summary>进入测高轮次：清相位 flag 并重置本轮采样。</summary>
        private FsmReturnCode BeginMeasureRound(int round)
        {
            //_device.CurrentMeasureRound = round;
            _device.MeasureContext.ResetForRound(round);
            _measurePhaseSent = _measureOmmMoveSent = _measureTableMoved = _probeActuateStarted = false;
            _measureMainValveSent = _measureWaterWaitStarted = _measureWheelOmmSent = _measureDustSent = false;
            _measurePrepValveIndex = 0;
            _measurePrepValveSent = false;
            _lastAngleThicknesses.Clear();
            Logs.LogInfo($"[OperationFsm] Measure 轮次准备 R{round}");
            return FsmReturnCode.Next;
        }

        /// <summary>R2+ 测高前关转台/面/主轴清洗阀（主控阀在下一步单独关；转台阀可能已在 SparkOut 关闭）。</summary>
        private FsmReturnCode MeasurePrep_CloseGrindValves(object arg)
        {
            if (SkipWaterPath)
                return FsmReturnCode.Next;

            if (_measurePrepValveIndex < MeasurePrepValvesToClose.Length)
            {
                var valve = MeasurePrepValvesToClose[_measurePrepValveIndex];
                if (!_measurePrepValveSent)
                {
                    Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] 关加工清洗阀: {valve}");
                    if (!_device.CylinderSync.BeginRetract(valve))
                        return FailChain($"Measure R{_device.MeasureContext.Round} 关加工清洗阀发令失败: {valve}");
                    _measurePrepValveSent = true;
                    return FsmReturnCode.Continue;
                }

                if (!_device.CylinderSync.PollComplete(out var timedOut))
                {
                    if (timedOut)
                    {
                        _measurePrepValveSent = false;
                        return FailChain($"Measure R{_device.MeasureContext.Round} 关加工清洗阀超时: {valve}");
                    }
                    return FsmReturnCode.Continue;
                }

                _measurePrepValveSent = false;
                _measurePrepValveIndex++;
                return FsmReturnCode.Continue;
            }

            _measurePrepValveIndex = 0;
            Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] 加工清洗阀已全部关闭");
            return FsmReturnCode.Next;
        }

        /// <summary>测高前关主控阀（对齐旧 OMMCylinderOpenDoor 首步）。</summary>
        private FsmReturnCode Measure_CloseMainValve(object arg)
        {
            if (SkipWaterPath)
                return FsmReturnCode.Next;

            if (!_measureMainValveSent)
            {
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] 关主控阀");
                if (!_device.CylinderSync.BeginRetract(CylinderType.MainControlValve_Sol))
                    return FailChain("Measure 关主控阀发令失败");
                _measureMainValveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.CylinderSync.PollComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _measureMainValveSent = false;
                    return FailChain("Measure 关主控阀超时");
                }
                return FsmReturnCode.Continue;
            }

            _measureMainValveSent = false;
            Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] 主控阀已关");
            return FsmReturnCode.Next;
        }

        /// <summary>关主控后等无水：DI false=有水，等 Value==true（有意纠正旧码关水等待笔误）。</summary>
        private FsmReturnCode Measure_WaitWaterStopped(object arg)
        {
            if (SkipWaterPath)
                return FsmReturnCode.Next;

            var roundLabel = $"Measure R{_device.MeasureContext.Round}";
            if (!_measureWaterWaitStarted)
            {
                _measureWaterWaitStarted = true;
                _measureWaterWaitStartUtc = DateTime.UtcNow;
                _measureWaterSnapshotUtc = DateTime.UtcNow;
                Logs.LogInfo(
                    $"[{roundLabel}] 等水停：极性 false=有水，等 Value==true，超时={GeneralCleaningWaterTimeoutMs}ms " +
                    FormatWaterCircuitSnapshot(WaterWaitTargetNoWater));
                return FsmReturnCode.Continue;
            }

            // false=有水 → 无水时 Value==true
            var waterGone = _device.ControlCard.IOEntity[DI.GeneralCleaningWaterDetection].Value;
            if (waterGone)
            {
                var elapsed = (DateTime.UtcNow - _measureWaterWaitStartUtc).TotalMilliseconds;
                Logs.LogInfo(
                    $"[{roundLabel}] 水已停，耗时={elapsed:F0}ms " +
                    FormatWaterCircuitSnapshot(WaterWaitTargetNoWater));
                _measureWaterWaitStarted = false;
                _measureWaterSnapshotUtc = default;
                return FsmReturnCode.Next;
            }

            if ((DateTime.UtcNow - _measureWaterWaitStartUtc).TotalMilliseconds > GeneralCleaningWaterTimeoutMs)
            {
                _measureWaterWaitStarted = false;
                _measureWaterSnapshotUtc = default;
                return FailChain(
                    $"{roundLabel} 等水停超时（{GeneralCleaningWaterTimeoutMs}ms）" +
                    FormatWaterCircuitSnapshot(WaterWaitTargetNoWater));
            }

            TryLogWaterWaitSnapshot($"{roundLabel} 等水停", WaterWaitTargetNoWater, ref _measureWaterSnapshotUtc);
            return FsmReturnCode.Continue;
        }

        /// <summary>打开 OMM 门气缸（须已关主控且水停）。</summary>
        private FsmReturnCode Measure_CylinderOpenDoor(object arg)
        {
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            if (!_measurePhaseSent)
            {
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] OMM 门开门");
                if (!_device.CylinderSync.BeginExtend(CylinderType.OMMDoor))
                    return FailChain("Measure OMM 门气缸开门发令失败");
                _measurePhaseSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.CylinderSync.PollComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _measurePhaseSent = false;
                    return FailChain("Measure OMM 门气缸开门超时");
                }
                return FsmReturnCode.Continue;
            }

            _measurePhaseSent = false;
            return FsmReturnCode.Next;
        }

        /// <summary>打开测高除尘阀（每轮，对齐旧 OMMMoveToDetectPos）。</summary>
        private FsmReturnCode Measure_DustOn(object arg)
        {
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            if (!_measureDustSent)
            {
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] 开除尘阀");
                if (!_device.CylinderSync.BeginExtend(CylinderType.HeightMeasurementDustRemoval_Sol))
                    return FailChain("Measure 开除尘阀发令失败");
                _measureDustSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.CylinderSync.PollComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _measureDustSent = false;
                    return FailChain("Measure 开除尘阀超时");
                }
                return FsmReturnCode.Continue;
            }

            _measureDustSent = false;
            return FsmReturnCode.Next;
        }

        /// <summary>OMM 轴到开阀测量位。</summary>
        private FsmReturnCode Measure_MoveToDetectPos(object arg)
        {
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            if (!_measureOmmMoveSent)
            {
                var pos = _device.SystemConfigManager.OMMAxisParams.开阀测量位;
                var speed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.OMM]?.RunSpeed ?? 0;
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] OMM→开阀测量位 pos={pos:F1} speed={speed:F1}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.OMM, pos, speed))
                    return FailChain("Measure OMM 到开阀测量位命令失败");
                _measureOmmMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _measureOmmMoveSent = false;
                    return FailMotionChain("Measure OMM 到开阀测量位移动失败");
                }
                return FsmReturnCode.Continue;
            }

            _measureOmmMoveSent = false;
            return FsmReturnCode.Next;
        }

        /// <summary>转台绝对定位到指定测高角度；速度按 rpm（Table Type=2）。</summary>
        private FsmReturnCode Measure_TurnTable(int angleIndex)
        {
            _device.MeasureContext.AngleIndex = angleIndex;
            var label = OperationMeasureContext.AngleLabels[angleIndex];

            if (SkipDemoMotion)
            {
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] Demo 转台到 {label}");
                return FsmReturnCode.Next;
            }

            if (!_measureTableMoved)
            {
                var pos = GetTableAnglePosition(angleIndex);
                var speedRpm = Prm.Recipe?.FirstTableSpeed ?? 0;
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] 转台到 {label} pos={pos:F1} speed={speedRpm:F1} rpm");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Table, pos, speedRpm))
                    return FailChain($"Measure 转台到 {label} 命令失败");
                _measureTableMoved = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    var targetPos = GetTableAnglePosition(angleIndex);
                    var state = _device.ControlCard.GetMachinbeState(AxisType.Table);
                    var actualPos = _device.ControlCard.GetActualPosition((ushort)AxisType.Table);
                    Logs.LogError(
                        $"[Measure R{_device.MeasureContext.Round}] 转台超时 {label}(idx={angleIndex}): " +
                        $"state={state} pos={actualPos:F1} target={targetPos:F1}");
                    _measureTableMoved = false;
                    return FailMotionChain($"Measure 转台到 {label} 移动失败");
                }
                return FsmReturnCode.Continue;
            }

            _measureTableMoved = false;
            return FsmReturnCode.Next;
        }

        /// <summary>四探针下降到位后：稳定采样四通道，片厚=通道0/1/2−通道3。</summary>
        private FsmReturnCode Measure_OpenValveSample(int angleIndex)
        {
            var label = OperationMeasureContext.AngleLabels[angleIndex];
            if (_probeLastSampleAngleIndex != angleIndex)
            {
                _probeAngleRetryCount = 0;
                _probeLastSampleAngleIndex = angleIndex;
                _probeTableSettleSatisfied = false;
            }

            if (SkipProbeSamples)
                return AppendAngleSample(label, CreateDemoAngleSample(angleIndex));

            if (_probeRetryRetractPending)
                return PollProbeRetryRetract(label);

            if (_probeSampleDelayActive)
                return PollProbeSampleDelay(label);

            if (!_probeActuateStarted)
            {
                if (_probeAngleRetryCount == 0 && !_probeTableSettleSatisfied)
                {
                    if (!_probeTableSettleActive)
                    {
                        _probeTableSettleActive = true;
                        _probeTableSettleStartUtc = DateTime.UtcNow;
                        Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] {label} 转台到位后静置 {ProbeTableSettleMs}ms");
                        return FsmReturnCode.Continue;
                    }

                    var settleMs = (DateTime.UtcNow - _probeTableSettleStartUtc).TotalMilliseconds;
                    if (settleMs < ProbeTableSettleMs)
                        return FsmReturnCode.Continue;

                    _probeTableSettleActive = false;
                    _probeTableSettleSatisfied = true;
                    Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] {label} 转台静置 {ProbeTableSettleMs}ms 完成");
                }

                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] {label} 探针下降");
                if (!BeginProbeActuate(extend: true))
                    return FailChain($"Measure {label} 探针下降发令失败");
                return FsmReturnCode.Continue;
            }

            if (!PollProbeActuate(out var timedOut))
            {
                if (timedOut)
                {
                    _probeActuateStarted = false;
                    ResetProbeSampleDelay();
                    return FailChain($"Measure {label} 探针下降超时");
                }
                return FsmReturnCode.Continue;
            }

            _probeActuateStarted = false;
            _probeSampleDelayActive = true;
            _probeSampleDelayStartUtc = DateTime.UtcNow;
            _probeSampleLogged300 = false;
            _probeSampleLastPollUtc = DateTime.MinValue;
            _probeStableHitCount = 0;
            _probeLastStableCandidate = null;
            LogProbeMeasureContext(label, "伸出到位+0ms");
            return FsmReturnCode.Continue;
        }

        /// <summary>采样失败后缩回探针，完成后重新伸出采样（每角最多 1 次）。</summary>
        private FsmReturnCode PollProbeRetryRetract(string label)
        {
            if (!_probeActuateStarted)
            {
                if (!BeginProbeActuate(extend: false))
                    return FailChain($"Measure {label} 重试缩回发令失败");
                return FsmReturnCode.Continue;
            }

            if (!PollProbeActuate(out var timedOut))
            {
                if (timedOut)
                {
                    _probeActuateStarted = false;
                    _probeRetryRetractPending = false;
                    return FailChain($"Measure {label} 重试缩回超时");
                }
                return FsmReturnCode.Continue;
            }

            _probeActuateStarted = false;
            _probeRetryRetractPending = false;
            ResetProbeSampleDelay();
            Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] {label} 重试：探针缩回完成，重新下降");
            if (!BeginProbeActuate(extend: true))
                return FailChain($"Measure {label} 重试伸出发令失败");
            return FsmReturnCode.Continue;
        }

        /// <summary>最短等待 500ms 后每 100ms 轮询，连续 3 次稳定则正式采样。</summary>
        private FsmReturnCode PollProbeSampleDelay(string label)
        {
            var elapsedMs = (DateTime.UtcNow - _probeSampleDelayStartUtc).TotalMilliseconds;

            if (!_probeSampleLogged300 && elapsedMs >= ProbeSampleDelayMs1)
            {
                _probeSampleLogged300 = true;
                LogProbeMeasureContext(label, "延时300ms");
            }

            if (BypassProbeThicknessGates)
            {
                if (elapsedMs < ProbeSampleDelayMs2)
                    return FsmReturnCode.Continue;

                var quickPeek = _device.ProbeSync.PeekAngleSample();
                if (quickPeek == null)
                {
                    if (elapsedMs >= ProbeSampleStableTimeoutMs)
                    {
                        if (BypassMeasureDressGates)
                        {
                            Logs.LogWarning(
                                $"[Measure R{_device.MeasureContext.Round}] {label} 探针读数超时 {ProbeSampleStableTimeoutMs}ms，已屏蔽片厚门禁跳过本角");
                            ResetProbeSampleDelay();
                            return FsmReturnCode.Next;
                        }

                        return SkipProbeAngleSample(label, "配方厚度模式：探针读数超时");
                    }

                    return FsmReturnCode.Continue;
                }

                if (elapsedMs >= ProbeSampleStableTimeoutMs)
                {
                    var modeTag = BypassMeasureDressGates ? "联调屏蔽片厚" : "配方厚度";
                    Logs.LogWarning(
                        $"[Measure R{_device.MeasureContext.Round}] {label} {modeTag}：稳定采样未完成，采用延时后单次读数");
                }

                var logTag = BypassMeasureDressGates ? "联调采样" : "配方厚度模式采样";
                var ctxSuffix = BypassMeasureDressGates ? "联调屏蔽片厚门禁" : "工艺用配方厚度";
                return FinalizeProbeSample(label, logTag, ctxSuffix);
            }

            if (elapsedMs >= ProbeSampleStableTimeoutMs)
            {
                LogProbeMeasureContext(label, "稳定采样超时");
                var fallbackSample = _device.ProbeSync.PeekAngleSample();
                if (fallbackSample != null && ProbeSampleValidation.TryAcceptTimeoutFallback(fallbackSample, Prm.Recipe, out var fbReason))
                {
                    Logs.LogWarning(
                        $"[Measure R{_device.MeasureContext.Round}] {label} 稳定采样超时 {ProbeSampleStableTimeoutMs}ms，超时兜底接受: {fbReason}");
                    return FinalizeProbeSample(label, "超时兜底采样", $"稳定超时兜底 {ProbeSampleStableTimeoutMs}ms");
                }

                var rejectDetail = fallbackSample != null
                    ? ProbeSampleValidation.DescribeSampleRejection(fallbackSample, Prm.Recipe)
                    : "探针未初始化";
                Logs.LogWarning(
                    $"[Measure R{_device.MeasureContext.Round}] {label} 稳定采样超时 {ProbeSampleStableTimeoutMs}ms，兜底未通过: {rejectDetail}");

                return SkipProbeAngleSample(label, $"稳定采样超时 {ProbeSampleStableTimeoutMs}ms");
            }

            if (elapsedMs < ProbeSampleDelayMs2)
                return FsmReturnCode.Continue;

            var now = DateTime.UtcNow;
            if ((now - _probeSampleLastPollUtc).TotalMilliseconds < ProbeSampleStablePollMs)
                return FsmReturnCode.Continue;

            _probeSampleLastPollUtc = now;

            var peek = _device.ProbeSync.PeekAngleSample();
            if (peek == null)
                return FsmReturnCode.Continue;

            var recipe = Prm.Recipe;
            if (!ProbeSampleValidation.IsStableCandidate(
                    peek, recipe, _probeLastStableCandidate, ProbeSampleStableToleranceUm, out _))
            {
                _probeStableHitCount = 0;
                _probeLastStableCandidate = null;
                return FsmReturnCode.Continue;
            }

            _probeStableHitCount++;
            _probeLastStableCandidate = peek;

            if (_probeStableHitCount < ProbeSampleStableRequiredHits)
                return FsmReturnCode.Continue;

            return FinalizeProbeSample(label, "稳定采样", $"稳定={ProbeSampleStableRequiredHits}次");
        }

        /// <summary>正式打 log 并归档本角度采样。</summary>
        private FsmReturnCode FinalizeProbeSample(string label, string logTag, string ctxSuffix)
        {
            ResetProbeSampleDelay();

            var omm = _device.ControlCard.GetActualPosition((ushort)AxisType.OMM);
            var table = _device.ControlCard.GetActualPosition((ushort)AxisType.Table);
            var ctx = $"OMM={omm:F2} Table={table:F2} 探针=伸出 {ctxSuffix}";
            var sample = _device.ProbeSync.ReadAngleSample($"{label} {logTag}", ctx);
            if (sample == null)
                return FailChain($"Measure {label} 探针读数失败（未初始化）");

            return AppendAngleSample(label, sample);
        }

        /// <summary>本角无有效片厚：Warning 跳过，继续下一角（6 角必须转完）。</summary>
        private FsmReturnCode SkipProbeAngleSample(string label, string reason)
        {
            ResetProbeSampleDelay();
            _probeAngleRetryCount = 0;
            _probeRetryRetractPending = false;
            Logs.LogWarning(
                $"[Measure R{_device.MeasureContext.Round}] {label} 本角丢弃: {reason}，继续下一角");
            return FsmReturnCode.Next;
        }

        /// <summary>采样/归档失败：联调 Bypass 跳过；生产片厚门禁已改 SkipProbeAngleSample，此处仅保留 Bypass 与历史重试路径。</summary>
        private FsmReturnCode FailProbeAngleSample(string label, string reason)
        {
            if (BypassMeasureDressGates)
            {
                ResetProbeSampleDelay();
                _probeAngleRetryCount = 0;
                _probeRetryRetractPending = false;
                Logs.LogWarning(
                    $"[OperationFsm] [Measure R{_device.MeasureContext.Round}] {label} {reason}，已屏蔽探针片厚门禁，跳过本角");
                return FsmReturnCode.Next;
            }

            if (_probeAngleRetryCount < ProbeAngleMaxRetry)
            {
                _probeAngleRetryCount++;
                _probeRetryRetractPending = true;
                Logs.LogWarning($"[Measure R{_device.MeasureContext.Round}] {label} {reason}，开始重试 {_probeAngleRetryCount}/{ProbeAngleMaxRetry}");
                return FsmReturnCode.Continue;
            }

            var peek = _device.ProbeSync.PeekAngleSample();
            var detail = peek != null
                ? ProbeSampleValidation.DescribeSampleRejection(peek, Prm.Recipe)
                : null;
            var fullReason = string.IsNullOrEmpty(detail) ? reason : $"{reason}：{detail}";
            return FailChain($"Measure {label} {fullReason}");
        }

        /// <summary>清除探针延时/稳定采样状态（不含转台静置；静置由换角与完成分支管理）。</summary>
        private void ResetProbeSampleDelay()
        {
            _probeSampleDelayActive = false;
            _probeSampleLogged300 = false;
            _probeSampleLastPollUtc = DateTime.MinValue;
            _probeStableHitCount = 0;
            _probeLastStableCandidate = null;
        }

        /// <summary>打当前 OMM/转台位置与四通道探针快照。</summary>
        private void LogProbeMeasureContext(string label, string phase)
        {
            var omm = _device.ControlCard.GetActualPosition((ushort)AxisType.OMM);
            var table = _device.ControlCard.GetActualPosition((ushort)AxisType.Table);
            var ctx = $"OMM={omm:F2} Table={table:F2} 探针=伸出";
            _device.ProbeSync.LogChannelSnapshot($"{label} {phase}", ctx);
        }

        /// <summary>四探针上升到位，并归档本角度片厚。</summary>
        private FsmReturnCode Measure_CloseValve(int angleIndex)
        {
            var label = OperationMeasureContext.AngleLabels[angleIndex];

            if (SkipDemoMotion)
            {
                _device.MeasureContext.AllAnglesData.AddRange(_lastAngleThicknesses);
                return FsmReturnCode.Next;
            }

            if (!_probeActuateStarted)
            {
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] {label} 探针上升");
                if (!BeginProbeActuate(extend: false))
                    return FailChain($"Measure {label} 探针上升发令失败");
                return FsmReturnCode.Continue;
            }

            if (!PollProbeActuate(out var timedOut))
            {
                if (timedOut)
                {
                    _probeActuateStarted = false;
                    return FailChain($"Measure {label} 探针上升超时");
                }
                return FsmReturnCode.Continue;
            }

            _probeActuateStarted = false;
            Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] {label} 探针上升到位");
            _device.MeasureContext.AllAnglesData.AddRange(_lastAngleThicknesses);
            return FsmReturnCode.Next;
        }

        /// <summary>测高数据处理；Round1：T0=max(片厚)预分配；R2+ Wear；空跑/联调短路亦走 ApplyWear 记账（写 T2/T3）。</summary>
        private FsmReturnCode Measure_ProcessData(object arg)
        {
            var ctx = _device.MeasureContext;
            var recipe = Prm.Recipe;

            if (UseOriginThickShortcut && ctx.Round >= 2)
            {
                if (recipe == null)
                    return FailChain("Measure 数据处理失败：无配方");

                double fake = ResolveShortcutMeasureThick(ctx.Round, recipe, ctx);
                if (fake <= 0)
                    return FailChain($"Measure 数据处理失败：短路厚度非法 Round={ctx.Round} thick={fake:F2}");

                ctx.ThickSampleCount = ctx.BatchData.Count;
                ctx.LastMeasureThick = fake;
                var modeTag = BypassMeasureDressGates ? "联调屏蔽片厚"
                    : ProbeActuateWithoutProcessGate ? "配方厚度" : "空跑";
                Logs.LogInfo(
                    $"[Measure R{ctx.Round}] {modeTag}：跳过实测厚度，LastMeasureThick={fake:F2}（batch={ctx.BatchData.Count} 点）→ Wear 记账");

                if (ctx.Round == 2)
                    return ApplyWear2AfterMeasure(fake);
                if (ctx.Round == 3)
                    return ApplyWear3AfterMeasure(fake);
                if (ctx.Round == 4)
                    return ApplyMeasure4Accounting(fake);
                return FsmReturnCode.Next;
            }

            var batch = ctx.BatchData;

            if (UseOriginThickShortcut && ctx.Round == 1)
            {
                if (recipe == null)
                    return FailChain("预分配失败：无配方");

                var t0Override = recipe.OriginThick;
                if (t0Override <= 0)
                    return FailChain($"预分配失败：配方 OriginThick 非法 ({t0Override:F2})");

                ctx.ThickSampleCount = batch.Count;
                ctx.LastMeasureThick = t0Override;
                var modeTag = BypassMeasureDressGates ? "联调屏蔽片厚"
                    : ProbeActuateWithoutProcessGate ? "配方厚度" : "空跑";
                Logs.LogInfo(
                    $"[Measure R1] {modeTag}：T0 使用配方 OriginThick={t0Override:F2}（实测 batch={batch.Count} 点，已忽略）");
                return ApplyPreallocationAfter1stMeasure(t0Override);
            }

            if (batch.Count == 0)
            {
                Logs.LogError($"[Measure R{ctx.Round}] 6 角均无有效片厚 batch=0");
                return FailChain($"Measure R{ctx.Round} 6 角均无有效片厚 batch=0");
            }

            ctx.ThickSampleCount = batch.Count;
            double measured;
            if (ctx.Round == 1)
                measured = batch.Max();
            else
                measured = Math.Round(batch.Average(), 0, MidpointRounding.AwayFromZero);

            var batchText = string.Join(",", batch.Select(v => v.ToString("F2")));
            Logs.LogInfo(
                $"[Measure R{ctx.Round}] 数据处理结果={measured:F2}（有效片厚点数={batch.Count} 明细=[{batchText}]）");

            if (ctx.Round == 1)
            {
                ctx.LastMeasureThick = measured;
                return ApplyPreallocationAfter1stMeasure(measured);
            }

            ctx.LastMeasureThick = measured;

            if (ctx.Round == 2)
                return ApplyWear2AfterMeasure(measured);

            if (ctx.Round == 3)
                return ApplyWear3AfterMeasure(measured);

            if (ctx.Round == 4)
                return ApplyMeasure4Accounting(measured);

            return FsmReturnCode.Next;
        }

        /// <summary>按算法写入 1st 位点与 2nd/3rd preview；SafetyZ=TouchZ−T0；2nd/3rd Safety 为 Gap 模型。</summary>
        private FsmReturnCode ApplyPreallocationAfter1stMeasure(double t0)
        {
            if (t0 <= 0)
                return FailChain($"预分配失败：T0 非法 ({t0:F2})");

            var recipe = Prm.Recipe;
            if (recipe == null)
                return FailChain("预分配失败：无配方");

            var ctx = _device.MeasureContext;
            var calTouchZ = _device.SystemConfigManager.SoftwareConfig.Z_AxisTableTouchPosition;
            if (calTouchZ <= 0)
                return FailChain($"预分配失败：TouchZ 非法（Z_AxisTableTouchPosition={calTouchZ:F2}）");

            var wheelWearAccum = recipe.WheelWearAccumulated;
            var touchZ = calTouchZ + wheelWearAccum;

            var tableThick = ctx.TableThickSamples.Count > 0
                ? ctx.TableThickSamples.Average()
                : 0;

            var totalGrind = recipe.TotalGrindAmount;
            var a2 = recipe.SecondWorkWear;
            var a3 = recipe.ThirdWorkWear;
            if (totalGrind <= 0)
                return FailChain($"预分配失败：总磨量非法 ({totalGrind:F2})");
            if (totalGrind <= a2 + a3)
                return FailChain($"预分配失败：总磨量({totalGrind:F1})须大于 A2+A3({a2 + a3:F1})");
            var targetThick = t0 - totalGrind;
            if (targetThick <= 0)
                return FailChain($"预分配失败：目标厚度非法 T0={t0:F1} TotalGrind={totalGrind:F1} Target={targetThick:F1}");
            if (recipe.MiniThickLimit > 0 && targetThick < recipe.MiniThickLimit)
                return FailChain($"预分配失败：目标厚度({targetThick:F1})低于 MiniThickLimit({recipe.MiniThickLimit:F1})");
            var a1 = t0 - targetThick - a2 - a3;
            var gaps = GetRecipeGaps(recipe);

            var safetyZ = touchZ - t0;
            var rapidZ = safetyZ - gaps.RapidGap;
            var firstZ = safetyZ + a1;
            var secondZ = firstZ + a2;
            var thirdZ = secondZ + a3;
            var approach = ComputeApproachZ(secondZ, thirdZ, gaps);

            var gate = ValidateAllocationGates(
                touchZ, t0, targetThick, rapidZ, safetyZ, firstZ,
                secondZ, thirdZ, approach.EscapeZ, approach.RapidZ2, approach.SafetyZ2,
                approach.RapidZ3, approach.SafetyZ3);
            if (gate != null)
                return gate.Value;

            ctx.T0 = t0;
            ctx.TargetThick = targetThick;
            ctx.TableThick = tableThick;
            ctx.TouchZ = touchZ;
            ctx.A1 = a1;
            ctx.A2 = a2;
            ctx.A3 = a3;
            ctx.RapidZ = rapidZ;
            ctx.SafetyZ = safetyZ;
            ctx.FirstZ = firstZ;
            ctx.SecondZ = secondZ;
            ctx.ThirdZ = thirdZ;
            ctx.EscapeZ = approach.EscapeZ;
            ctx.RapidZ2 = approach.RapidZ2;
            ctx.SafetyZ2 = approach.SafetyZ2;
            ctx.RapidZ3 = approach.RapidZ3;
            ctx.SafetyZ3 = approach.SafetyZ3;
            ctx.WearRevision = 0;
            ctx.T2 = ctx.T3 = ctx.Wear2 = ctx.Wear3 = 0;
            var wheelParams = _device.SystemConfigManager.WheelAxisParams;
            var wheelWait = wheelParams?.等待位 ?? 0;
            var ommPos = wheelParams?.OMMPos ?? 0;
            if (!(ommPos > 0))
                ommPos = 0;
            FillStagePlans(
                ctx, recipe,
                rapidZ, safetyZ, firstZ, secondZ, thirdZ, approach.EscapeZ,
                approach.RapidZ2, approach.SafetyZ2, approach.RapidZ3, approach.SafetyZ3,
                wheelWait, ommPos);
            ctx.PreallocationDone = true;
            _device.NotifyMeasureAllocationChanged();

            var tableThickSamples = ctx.TableThickSamples.Count > 0
                ? string.Join(",", ctx.TableThickSamples.Select(v => v.ToString("F2")))
                : "—";
            Logs.LogInfo(
                $"[预分配] T0={t0:F1} TouchZ(标定)={calTouchZ:F1} WheelWearAccumulated={wheelWearAccum:F1} EffectiveTouchZ={touchZ:F1} TableThick(CH3)={tableThick:F1} TotalGrind={totalGrind:F1} TargetThick={targetThick:F1} " +
                $"A1={a1:F1} A2={a2:F1} A3={a3:F1} " +
                $"台厚样本数={ctx.TableThickSamples.Count} 台厚明细=[{tableThickSamples}] " +
                $"RapidZ={rapidZ:F1} SafetyZ={safetyZ:F1}(=TouchZ-T0) FirstZ={firstZ:F1} RapidGap={gaps.RapidGap:F1} " +
                $"SecondZ(preview)={secondZ:F1} ThirdZ(preview)={thirdZ:F1} EscapeZ={approach.EscapeZ:F1} " +
                $"RapidZ2={approach.RapidZ2:F1} SafetyZ2={approach.SafetyZ2:F1}(Gap) RapidZ3={approach.RapidZ3:F1} SafetyZ3={approach.SafetyZ3:F1}(Gap) " +
                $"片厚点数={ctx.ThickSampleCount}（R2/R3 将走 Wear 闭环）");
            return FsmReturnCode.Next;
        }

        /// <summary>测高2 后 Wear2：补 TouchZ；开 Dress 时不写 Grind 位点，待 Dress_Complete 重算。</summary>
        private FsmReturnCode ApplyWear2AfterMeasure(double t2)
        {
            var ctx = _device.MeasureContext;
            if (!ctx.PreallocationDone)
                return FailChain("Wear2 失败：尚未预分配");

            var recipe = Prm.Recipe;
            if (recipe == null)
                return FailChain("Wear2 失败：无配方");

            if (ctx.T0 <= 0)
                return FailChain($"Wear2 失败：T0 非法 ({ctx.T0:F2})");

            if (t2 <= 0)
                return FailChain($"Wear2 失败：T2 非法 ({t2:F2})");

            var touchZBefore = ctx.TouchZ;
            var wear2 = EffectiveWearForProcess(ctx.A1 - (ctx.T0 - t2), "Wear2");
            ctx.T2 = t2;
            ctx.Wear2 = wear2;
            ctx.TouchZ = touchZBefore + wear2;
            TryPersistWheelWearAccumulated(wear2, "Wear2");
            var passGate = EvaluateGrindPass(1, wear2, recipe.Wear2MaxLimit, "Wear2");
            if (passGate != null)
                return passGate.Value;

            if (recipe.AutoDress2ndGrindUse)
            {
                Logs.LogInfo(
                    $"[Wear] R2 T0={ctx.T0:F1} T2={t2:F1} Wear2={wear2:F1} TouchZ {touchZBefore:F1}->{ctx.TouchZ:F1} " +
                    "待 Dress 重算 SecondZ");
                return FsmReturnCode.Next;
            }

            var recalc = RecalcGrindPositions(2, false);
            if (recalc != null)
                return recalc.Value;

            _device.NotifyMeasureAllocationChanged();
            Logs.LogInfo(
                $"[Wear] R2 T0={ctx.T0:F1} T2={t2:F1} Wear2={wear2:F1} TouchZ {touchZBefore:F1}->{ctx.TouchZ:F1} " +
                $"SecondZ={ctx.SecondZ:F1} ThirdZ(preview)={ctx.ThirdZ:F1}");
            return FsmReturnCode.Next;
        }

        /// <summary>测高3 后 Wear3：补 TouchZ；开 Dress 时不写 ThirdZ，待 Dress_Complete 重算。</summary>
        private FsmReturnCode ApplyWear3AfterMeasure(double t3)
        {
            var ctx = _device.MeasureContext;
            if (!ctx.PreallocationDone)
                return FailChain("Wear3 失败：尚未预分配");

            if (ctx.WearRevision < 1 || ctx.T2 <= 0)
                return FailChain($"Wear3 失败：须先完成 Wear2（WearRevision={ctx.WearRevision} T2={ctx.T2:F2}）");

            var recipe = Prm.Recipe;
            if (recipe == null)
                return FailChain("Wear3 失败：无配方");

            if (t3 <= 0)
                return FailChain($"Wear3 失败：T3 非法 ({t3:F2})");

            var touchZBefore = ctx.TouchZ;
            var wear3 = EffectiveWearForProcess(ctx.A2 - (ctx.T2 - t3), "Wear3");
            ctx.T3 = t3;
            ctx.Wear3 = wear3;
            ctx.TouchZ = touchZBefore + wear3;
            TryPersistWheelWearAccumulated(wear3, "Wear3");
            var passGate = EvaluateGrindPass(2, wear3, recipe.Wear3MaxLimit, "Wear3");
            if (passGate != null)
                return passGate.Value;

            if (recipe.AutoDress3rdGrindUse)
            {
                Logs.LogInfo(
                    $"[Wear] R3 T2={ctx.T2:F1} T3={t3:F1} Wear3={wear3:F1} TouchZ {touchZBefore:F1}->{ctx.TouchZ:F1} " +
                    "待 Dress 重算 ThirdZ");
                return FsmReturnCode.Next;
            }

            var recalc = RecalcGrindPositions(3, false);
            if (recalc != null)
                return recalc.Value;

            _device.NotifyMeasureAllocationChanged();
            Logs.LogInfo(
                $"[Wear] R3 T2={ctx.T2:F1} T3={t3:F1} Wear3={wear3:F1} TouchZ {touchZBefore:F1}->{ctx.TouchZ:F1} " +
                $"ThirdZ={ctx.ThirdZ:F1} EscapeZ={ctx.EscapeZ:F1}");
            return FsmReturnCode.Next;
        }

        /// <summary>Wear/Dress 后统一重算 Grind 位点；applyDressToTooth 时 TouchZ += (Wear-Gap)/2。</summary>
        private FsmReturnCode? RecalcGrindPositions(int stage, bool applyDressToTooth)
        {
            var ctx = _device.MeasureContext;
            var recipe = Prm.Recipe;
            if (recipe == null)
                return FailChain("算位失败：无配方");

            if (applyDressToTooth)
            {
                var gap = recipe.AutoDressSafetyGap;
                var wear = recipe.AutoDressDressWear;
                if (wear <= gap)
                {
                    var wearGate = FailIfInvalidPosition(
                        false,
                        "[Dress] wear<=gap",
                        $"[Dress] 算位失败：AutoDressDressWear({wear:F1})须>Gap({gap:F1})");
                    if (wearGate != null)
                        return wearGate;
                }
                else
                {
                    var dressToTooth = (wear - gap) / 2.0;
                    var touchZBefore = ctx.TouchZ;
                    ctx.TouchZ = touchZBefore + dressToTooth;
                    TryPersistWheelWearAccumulated(dressToTooth, $"Dress stage={stage}");
                    Logs.LogInfo(
                        $"[Dress] TouchZ {touchZBefore:F1}->{ctx.TouchZ:F1} dressToTooth={dressToTooth:F1} (Wear={wear:F0} Gap={gap:F0})");
                }
            }

            if (stage == 2)
            {
                if (ctx.T2 <= 0)
                    return FailChain("Wear2/Dress 算位失败：T2 非法");

                var secondZ = ctx.TouchZ - ctx.T2 + ctx.A2;
                var thirdZPreview = secondZ + ctx.A3;
                var gaps = GetRecipeGaps(recipe);
                var approach = ComputeApproachZ(secondZ, thirdZPreview, gaps);

                var gate = ValidateWear2Gates(
                    ctx.FirstZ, secondZ, thirdZPreview, approach.EscapeZ,
                    approach.RapidZ2, approach.SafetyZ2, approach.RapidZ3, approach.SafetyZ3);
                if (gate != null)
                    return gate.Value;

                ctx.SecondZ = secondZ;
                ctx.ThirdZ = thirdZPreview;
                ctx.EscapeZ = approach.EscapeZ;
                ctx.RapidZ2 = approach.RapidZ2;
                ctx.SafetyZ2 = approach.SafetyZ2;
                ctx.RapidZ3 = approach.RapidZ3;
                ctx.SafetyZ3 = approach.SafetyZ3;
                ctx.WearRevision = 1;

                PatchStagePlansAfterWear2(ctx, secondZ, thirdZPreview, approach);
                Logs.LogInfo(
                    $"[Dress] SecondZ={secondZ:F1} ThirdZ(preview)={thirdZPreview:F1} EscapeZ={approach.EscapeZ:F1} " +
                    $"RapidZ2={approach.RapidZ2:F1} SafetyZ2={approach.SafetyZ2:F1}");
                return null;
            }

            if (stage == 3)
            {
                if (ctx.WearRevision < 1 || ctx.T2 <= 0)
                    return FailChain($"Wear3/Dress 算位失败：须先 Wear2（WearRevision={ctx.WearRevision}）");

                var targetThick = ctx.TargetThick;
                if (targetThick <= 0)
                    return FailChain($"Wear3/Dress 算位失败：TargetThick 非法 ({targetThick:F2})");
                var thirdZ = ctx.TouchZ - targetThick;
                var gaps = GetRecipeGaps(recipe);
                var safetyZ3 = thirdZ - gaps.ThirdGap;
                var rapidZ3 = safetyZ3 - gaps.RapidGap;
                var escapeZ = thirdZ - gaps.EscapeDis;

                var gate = ValidateAllocationGates(
                    ctx.TouchZ, ctx.T0, targetThick, ctx.RapidZ, ctx.SafetyZ, ctx.FirstZ,
                    ctx.SecondZ, thirdZ, escapeZ, ctx.RapidZ2, ctx.SafetyZ2, rapidZ3, safetyZ3,
                    "Dress");
                if (gate != null)
                    return gate.Value;

                ctx.ThirdZ = thirdZ;
                ctx.EscapeZ = escapeZ;
                ctx.RapidZ3 = rapidZ3;
                ctx.SafetyZ3 = safetyZ3;
                ctx.WearRevision = 2;

                PatchStagePlansAfterWear3(ctx, thirdZ, escapeZ, rapidZ3, safetyZ3);
                Logs.LogInfo(
                    $"[Dress] ThirdZ={thirdZ:F1} EscapeZ={escapeZ:F1} SafetyZ3={safetyZ3:F1} RapidZ3={rapidZ3:F1}");
                return null;
            }

            return FailChain($"RecalcGrindPositions 未知 stage={stage}");
        }

        /// <summary>测高4 终检：TouchZ 记账，不改磨削位点。</summary>
        private FsmReturnCode ApplyMeasure4Accounting(double t4)
        {
            var ctx = _device.MeasureContext;
            var recipe = Prm.Recipe;
            if (recipe == null)
                return FailChain("Measure R4 记账失败：无配方");

            if (t4 <= 0)
                return FailChain($"Measure R4 记账失败：T4 非法 ({t4:F2})");

            if (ctx.TargetThick <= 0)
                return FailChain($"Measure R4 记账失败：TargetThick 非法 ({ctx.TargetThick:F2})");

            var touchZBefore = ctx.TouchZ;
            var dT = EffectiveWearForProcess(t4 - ctx.TargetThick, "R4 dT");
            var wear4 = EffectiveWearForProcess(ComputeWear4Delta(t4), "Wear4 R4");
            ctx.TouchZ = touchZBefore + dT;
            if (!BypassGrindPassGate)
                TryPersistWear4AfterMeasure(t4);
            var passGate = EvaluateGrindPass(3, wear4, recipe.Wear4MaxLimit, "Wear4 R4");
            if (passGate != null)
                return passGate.Value;
            _device.NotifyMeasureAllocationChanged();

            Logs.LogInfo(
                $"[Wear] R4 T4={t4:F1} TargetThick={ctx.TargetThick:F1} dT={dT:F1} Wear4={wear4:F1} " +
                $"TouchZ {touchZBefore:F1}->{ctx.TouchZ:F1}（终检记账）");
            return FsmReturnCode.Next;
        }

        /// <summary>配方 Rapid/Gap/Escape 余量。</summary>
        private static RecipeGapParams GetRecipeGaps(Application.Recipe.Models.RecipeParameter recipe)
        {
            return new RecipeGapParams
            {
                RapidGap = recipe.RapidSafetyGap > 0 ? recipe.RapidSafetyGap : 200,
                SecondGap = recipe.SecondSafetyGap,
                ThirdGap = recipe.ThirdSafetyGap,
                EscapeDis = recipe.EscapeCutDis > 0 ? recipe.EscapeCutDis : 5
            };
        }

        /// <summary>2nd/3rd Approach 与 Escape 位点（Gap 模型）。</summary>
        private static ApproachZResult ComputeApproachZ(double secondZ, double thirdZ, RecipeGapParams gaps)
        {
            var safetyZ2 = secondZ - gaps.SecondGap;
            var rapidZ2 = safetyZ2 - gaps.RapidGap;
            var safetyZ3 = thirdZ - gaps.ThirdGap;
            var rapidZ3 = safetyZ3 - gaps.RapidGap;
            var escapeZ = thirdZ - gaps.EscapeDis;
            return new ApproachZResult
            {
                SafetyZ2 = safetyZ2,
                RapidZ2 = rapidZ2,
                SafetyZ3 = safetyZ3,
                RapidZ3 = rapidZ3,
                EscapeZ = escapeZ
            };
        }

        private struct RecipeGapParams
        {
            public double RapidGap;
            public double SecondGap;
            public double ThirdGap;
            public double EscapeDis;
        }

        private struct ApproachZResult
        {
            public double SafetyZ2;
            public double RapidZ2;
            public double SafetyZ3;
            public double RapidZ3;
            public double EscapeZ;
        }

        /// <summary>Wear2 门禁：不校验 preview ThirdZ 终厚上界。</summary>
        private FsmReturnCode? ValidateWear2Gates(
            double firstZ, double secondZ, double thirdZPreview, double escapeZ,
            double rapidZ2, double safetyZ2, double rapidZ3, double safetyZ3)
        {
            FsmReturnCode? gate;

            gate = FailIfInvalidPosition(
                firstZ < secondZ,
                "[Wear] 位点门禁(R2)",
                $"[Wear] 位点门禁失败(R2): FirstZ={firstZ:F1} SecondZ={secondZ:F1}");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                secondZ < thirdZPreview,
                "[Wear] 位点门禁(R2 链序)",
                $"[Wear] 位点门禁失败(R2 链序): SecondZ={secondZ:F1} ThirdZ(preview)={thirdZPreview:F1}");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                rapidZ2 > 0 && rapidZ2 < safetyZ2 && safetyZ2 < secondZ,
                "[Wear] 位点门禁(R2 2nd Approach)",
                $"[Wear] 位点门禁失败(R2 2nd Approach): RapidZ2={rapidZ2:F1} SafetyZ2={safetyZ2:F1} SecondZ={secondZ:F1}");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                rapidZ3 > 0 && rapidZ3 < safetyZ3 && safetyZ3 < thirdZPreview,
                "[Wear] 位点门禁(R2 3rd Approach preview)",
                $"[Wear] 位点门禁失败(R2 3rd Approach preview): RapidZ3={rapidZ3:F1} SafetyZ3={safetyZ3:F1} ThirdZ={thirdZPreview:F1}");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                escapeZ > 0 && escapeZ < thirdZPreview,
                "[Wear] 位点门禁(R2 Escape preview)",
                $"[Wear] 位点门禁失败(R2 Escape preview): EscapeZ={escapeZ:F1} ThirdZ={thirdZPreview:F1}");
            if (gate != null)
                return gate;

            return null;
        }

        /// <summary>Wear2 后更新 StagePlans 2nd~Escape 行。</summary>
        private static void PatchStagePlansAfterWear2(
            OperationMeasureContext ctx,
            double secondZ,
            double thirdZPreview,
            ApproachZResult approach)
        {
            var ommPos = GetStagePlanStartZ(ctx, "2nd Rapid");
            UpdateStagePlanRow(ctx, "2nd Rapid", approach.RapidZ2, ommPos);
            UpdateStagePlanRow(ctx, "2nd Safety", approach.SafetyZ2, approach.RapidZ2);
            UpdateStagePlanRow(ctx, "2nd Grind (preview)", secondZ, approach.SafetyZ2, "2nd Grind");
            UpdateStagePlanRow(ctx, "3rd Rapid", approach.RapidZ3, ommPos);
            UpdateStagePlanRow(ctx, "3rd Safety", approach.SafetyZ3, approach.RapidZ3);
            UpdateStagePlanRow(ctx, "3rd Grind (preview)", thirdZPreview, approach.SafetyZ3);
            UpdateStagePlanRow(ctx, "Escape", approach.EscapeZ, thirdZPreview);
        }

        /// <summary>Wear3 后更新 StagePlans 3rd/Escape 行。</summary>
        private static void PatchStagePlansAfterWear3(
            OperationMeasureContext ctx,
            double thirdZ,
            double escapeZ,
            double rapidZ3,
            double safetyZ3)
        {
            UpdateStagePlanRow(ctx, "3rd Rapid", rapidZ3, GetStagePlanStartZ(ctx, "3rd Rapid"));
            UpdateStagePlanRow(ctx, "3rd Safety", safetyZ3, rapidZ3);
            UpdateStagePlanRow(ctx, "3rd Grind (preview)", thirdZ, safetyZ3, "3rd Grind");
            UpdateStagePlanRow(ctx, "Escape", escapeZ, thirdZ);
        }

        private static double GetStagePlanStartZ(OperationMeasureContext ctx, string label)
        {
            var plan = FindStagePlan(ctx, label);
            return plan?.StartZUm ?? 0;
        }

        private static OperationStagePlan FindStagePlan(OperationMeasureContext ctx, string label)
        {
            foreach (var plan in ctx.StagePlans)
            {
                if (plan.Label == label)
                    return plan;
            }

            return null;
        }

        private static void UpdateStagePlanRow(
            OperationMeasureContext ctx,
            string label,
            double targetZ,
            double startZ,
            string newLabel = null)
        {
            var plan = FindStagePlan(ctx, label);
            if (plan == null)
                return;

            if (!string.IsNullOrEmpty(newLabel))
                plan.Label = newLabel;

            plan.SetMovement(startZ, targetZ);
        }

        /// <summary>预分配入库时冻结各阶段 Wheel 目标 Z、速度与移动预估用时（与 FSM 发令一致）。</summary>
        private static void FillStagePlans(
            OperationMeasureContext ctx,
            Application.Recipe.Models.RecipeParameter recipe,
            double rapidZ, double safetyZ, double firstZ, double secondZ, double thirdZ, double escapeZ,
            double rapidZ2, double safetyZ2, double rapidZ3, double safetyZ3,
            double wheelWaitPos, double ommPos)
        {
            ctx.StagePlans.Clear();
            var rapidRecipe = recipe.RapidMoveSpeed;

            void Add(string label, double z, double startZ, double speedUmPerSec)
            {
                var delta = Math.Abs(z - startZ);
                var estSec = speedUmPerSec > 0 ? delta / speedUmPerSec : 0;
                ctx.StagePlans.Add(new OperationStagePlan
                {
                    Label = label,
                    TargetZUm = z,
                    StartZUm = startZ,
                    DeltaZUm = delta,
                    EstimatedSeconds = estSec,
                    RecipeSpeed = speedUmPerSec,
                    SetSpeed = speedUmPerSec,
                    SpeedNote = string.Empty
                });
            }

            Add("1st Rapid", rapidZ, wheelWaitPos, rapidRecipe);
            Add("1st Safety", safetyZ, rapidZ, recipe.FirstSafetyGapSpeed);
            Add("1st Grind", firstZ, safetyZ, recipe.FirstFeedSpeed);
            Add("2nd Rapid", rapidZ2, ommPos, rapidRecipe);
            Add("2nd Safety", safetyZ2, rapidZ2, recipe.SecondSafetyGapSpeed);
            Add("2nd Grind (preview)", secondZ, safetyZ2, recipe.SecondFeedSpeed);
            Add("3rd Rapid", rapidZ3, ommPos, rapidRecipe);
            Add("3rd Safety", safetyZ3, rapidZ3, recipe.ThirdSafetyGapSpeed);
            Add("3rd Grind (preview)", thirdZ, safetyZ3, recipe.ThirdFeedSpeed);
            Add("Escape", escapeZ, thirdZ, recipe.EscapeCutSpeed);
        }

        /// <summary>预分配链上门禁：1st 厚度面 + 2nd/3rd Gap 接近 + First&lt;Second&lt;Third≤TouchZ−TargetThick。</summary>
        private FsmReturnCode? ValidateAllocationGates(
            double touchZ, double t0, double targetThick,
            double rapidZ, double safetyZ, double firstZ,
            double secondZ, double thirdZ, double escapeZ,
            double rapidZ2, double safetyZ2, double rapidZ3, double safetyZ3,
            string gatePrefix = "预分配")
        {
            FsmReturnCode? gate;

            gate = FailIfInvalidPosition(
                rapidZ > 0 && rapidZ < safetyZ && safetyZ < touchZ,
                $"[{gatePrefix}] 位点门禁(1st)",
                $"[{gatePrefix}] 位点门禁失败(1st): TouchZ={touchZ:F1} T0={t0:F1} RapidZ={rapidZ:F1} SafetyZ={safetyZ:F1}");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                rapidZ2 > 0 && rapidZ2 < safetyZ2 && safetyZ2 < secondZ,
                $"[{gatePrefix}] 位点门禁(2nd Approach)",
                $"[{gatePrefix}] 位点门禁失败(2nd Approach): RapidZ2={rapidZ2:F1} SafetyZ2={safetyZ2:F1} SecondZ={secondZ:F1}");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                rapidZ3 > 0 && rapidZ3 < safetyZ3 && safetyZ3 < thirdZ,
                $"[{gatePrefix}] 位点门禁(3rd Approach)",
                $"[{gatePrefix}] 位点门禁失败(3rd Approach): RapidZ3={rapidZ3:F1} SafetyZ3={safetyZ3:F1} ThirdZ={thirdZ:F1}");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                firstZ < secondZ && secondZ < thirdZ,
                $"[{gatePrefix}] 位点门禁(磨削链序)",
                $"[{gatePrefix}] 位点门禁失败(磨削链序): FirstZ={firstZ:F1} SecondZ={secondZ:F1} ThirdZ={thirdZ:F1}");
            if (gate != null)
                return gate;

            var finalZ = touchZ - targetThick;
            gate = FailIfInvalidPosition(
                thirdZ <= finalZ && thirdZ < touchZ,
                $"[{gatePrefix}] 位点门禁(终厚上界)",
                $"[{gatePrefix}] 位点门禁失败(终厚上界): ThirdZ={thirdZ:F1} TouchZ-TargetThick={finalZ:F1} TouchZ={touchZ:F1} TargetThick={targetThick:F1}");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                escapeZ > 0 && escapeZ < thirdZ,
                $"[{gatePrefix}] 位点门禁(Escape)",
                $"[{gatePrefix}] 位点门禁失败(Escape): EscapeZ={escapeZ:F1} ThirdZ={thirdZ:F1}");
            if (gate != null)
                return gate;

            return null;
        }

        /// <summary>关闭测高除尘阀（对齐旧 OMMBack）。</summary>
        private FsmReturnCode Measure_DustOff(object arg)
        {
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            if (!_measureDustSent)
            {
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] 关除尘阀");
                if (!_device.CylinderSync.BeginRetract(CylinderType.HeightMeasurementDustRemoval_Sol))
                    return FailChain("Measure 关除尘阀发令失败");
                _measureDustSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.CylinderSync.PollComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _measureDustSent = false;
                    return FailChain("Measure 关除尘阀超时");
                }
                return FsmReturnCode.Continue;
            }

            _measureDustSent = false;
            return FsmReturnCode.Next;
        }

        /// <summary>OMM 轴回等待位。</summary>
        private FsmReturnCode Measure_MoveOmmWait(object arg)
        {
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            if (!_measureOmmMoveSent)
            {
                var pos = _device.SystemConfigManager.OMMAxisParams.等待位;
                var speed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.OMM]?.RunSpeed ?? 0;
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] OMM→等待位 pos={pos:F1} speed={speed:F1}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.OMM, pos, speed))
                    return FailChain("Measure OMM 回等待位命令失败");
                _measureOmmMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _measureOmmMoveSent = false;
                    return FailMotionChain("Measure OMM 回等待位移动失败");
                }
                return FsmReturnCode.Continue;
            }

            _measureOmmMoveSent = false;
            return FsmReturnCode.Next;
        }

        /// <summary>测高结束开回主控阀（对齐旧 OMMBack；含 R1/R4）。</summary>
        private FsmReturnCode Measure_OpenMainValve(object arg)
        {
            if (SkipWaterPath)
                return FsmReturnCode.Next;

            if (!_measureMainValveSent)
            {
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] 开回主控阀");
                if (!_device.CylinderSync.BeginExtend(CylinderType.MainControlValve_Sol))
                    return FailChain("Measure 开回主控阀发令失败");
                _measureMainValveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.CylinderSync.PollComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _measureMainValveSent = false;
                    return FailChain("Measure 开回主控阀超时");
                }
                return FsmReturnCode.Continue;
            }

            _measureMainValveSent = false;
            Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] 主控阀已开回");
            return FsmReturnCode.Next;
        }

        /// <summary>关闭 OMM 门气缸（不做旧码 R2/R3 Dress 向 Wheel 回位）。</summary>
        private FsmReturnCode Measure_CylinderCloseDoor(object arg)
        {
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            if (!_measurePhaseSent)
            {
                Logs.LogInfo($"[Measure R{_device.MeasureContext.Round}] OMM 门关门");
                if (!_device.CylinderSync.BeginRetract(CylinderType.OMMDoor))
                    return FailChain("Measure OMM 门气缸关门发令失败");
                _measurePhaseSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.CylinderSync.PollComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _measurePhaseSent = false;
                    return FailChain("Measure OMM 门气缸关门超时");
                }
                return FsmReturnCode.Continue;
            }

            _measurePhaseSent = false;
            return FsmReturnCode.Next;
        }

        /// <summary>轮次结束：重磨 pending 优先于 Dress；按 round Goto 下一主态。</summary>
        private FsmReturnCode Measure_RoundComplete(int round)
        {
            if (round == 1 && Prm.StopAfter1stMeasure)
            {
                Logs.LogInfo("[OperationFsm] StopAfter1stMeasure：1stMeasure 完成，Goto 结束");
                return Goto("结束", "退出");
            }

            if (_pendingGrindRetryStage != 0)
            {
                var stage = _pendingGrindRetryStage;
                _pendingGrindRetryStage = 0;
                var main = stage == 1 ? "1stGrind" : stage == 2 ? "2ndGrind" : "3rdGrind";
                Logs.LogInfo($"[磨削及格] Measure R{round} → {main} 恢复加工冷却（重磨）");
                return Goto(main, "恢复加工冷却");
            }

            if (round == 1)
                return Goto("Origin", "内门降到工作位");
            if (round == 2)
                return Prm.Recipe?.AutoDress2ndGrindUse == true
                    ? Goto("2ndDress", "准备")
                    : Goto("2ndGrind", "恢复加工冷却");
            if (round == 3)
                return Prm.Recipe?.AutoDress3rdGrindUse == true
                    ? Goto("3rdDress", "准备")
                    : Goto("3rdGrind", "恢复加工冷却");
            if (round == 4)
                return Goto("UnLoading", "破真空");
            return FailChain($"Measure 未知轮次 R{round}");
        }

        private double GetTableAnglePosition(int angleIndex)
        {
            var p = _device.SystemConfigManager.TableAxisParams;
            switch (angleIndex)
            {
                case 0: return p.壹号正角度;
                case 1: return p.壹号负角度;
                case 2: return p.贰号正角度;
                case 3: return p.贰号负角度;
                case 4: return p.叁号正角度;
                case 5: return p.叁号负角度;
                default: throw new ArgumentOutOfRangeException(nameof(angleIndex), angleIndex, "测高角度索引越界");
            }
        }

        /// <summary>四探针并行伸出或缩回发令。</summary>
        private bool BeginProbeActuate(bool extend)
        {
            try
            {
                var action = extend ? "伸出" : "缩回";
                Logs.LogInfo($"[Measure] 探针{action}发令: {string.Join(", ", ProbeCylinders)}");

                foreach (var type in ProbeCylinders)
                {
                    var cyl = _device.CylinderManager.GetCylinder(type);
                    if (extend)
                        cyl.ExtendAsync(default).GetAwaiter().GetResult();
                    else
                        cyl.RetractAsync(default).GetAwaiter().GetResult();
                }

                _probeExtend = extend;
                _probeActuateStarted = true;
                _probeActuateStartedUtc = DateTime.UtcNow;
                if (!extend)
                    ResetProbeSampleDelay();
                return true;
            }
            catch (Exception ex)
            {
                Logs.LogError($"[Measure] 探针{(extend ? "下降" : "上升")}发令异常: {ex.Message}");
                _probeActuateStarted = false;
                ResetProbeSampleDelay();
                return false;
            }
        }

        /// <summary>轮询四探针全部到位；超时 timedOut=true。</summary>
        private bool PollProbeActuate(out bool timedOut)
        {
            timedOut = false;
            if (!_probeActuateStarted)
                return false;

            if ((DateTime.UtcNow - _probeActuateStartedUtc).TotalMilliseconds > ProbeActuateTimeoutMs)
            {
                timedOut = true;
                var pending = new List<string>();
                foreach (var type in ProbeCylinders)
                {
                    var status = _device.CylinderManager.GetCylinder(type).Status;
                    var ok = _probeExtend ? status.IsExtended : status.IsRetracted;
                    if (!ok)
                        pending.Add(type.ToString());
                }
                Logs.LogWarning(
                    $"[Measure] 探针{(_probeExtend ? "伸出" : "缩回")}超时 {ProbeActuateTimeoutMs}ms，未到位: {string.Join(", ", pending)}");
                return false;
            }

            foreach (var type in ProbeCylinders)
            {
                var status = _device.CylinderManager.GetCylinder(type).Status;
                var ok = _probeExtend ? status.IsExtended : status.IsRetracted;
                if (!ok)
                    return false;
            }

            return true;
        }

        /// <summary>将本角三片厚与 CH3 台厚写入上下文；有效片逐片入 BatchData，本角 0 片有效则跳过不停链。</summary>
        private FsmReturnCode AppendAngleSample(string label, ProbeAngleSample sample)
        {
            _lastAngleThicknesses.Clear();
            var ctx = _device.MeasureContext;
            var round = ctx.Round;
            var recipe = Prm.Recipe;

            if (BypassProbeThicknessGates)
            {
                if (sample.Ch4Valid && sample.Ch4 >= ProbeSampleValidation.MinTableThickArchiveUm)
                {
                    ctx.TableThickSamples.Add(sample.Ch4);
                    Logs.LogInfo($"[Measure R{round}] {label} 台厚(CH3)={sample.Ch4:F2} 已归档（仅记录）");
                }
                else if (sample.Ch4Valid)
                    Logs.LogInfo($"[Measure R{round}] {label} 台厚(CH3)={sample.Ch4:F2} 近归零（仅记录）");
                else
                    Logs.LogWarning($"[Measure R{round}] {label} 台厚(CH3) 无效={sample.Ch4:F2}");

                var modeTag = BypassMeasureDressGates ? "联调屏蔽片厚门禁" : "配方厚度模式";
                Logs.LogInfo(
                    $"[Measure R{round}] {label} 通道0={sample.Ch1:F2} 通道1={sample.Ch2:F2} 通道2={sample.Ch3:F2} 通道3(台厚)={sample.Ch4:F2} " +
                    $"片厚0={sample.Thick1:F2} 片厚1={sample.Thick2:F2} 片厚2={sample.Thick3:F2} {modeTag}：实测仅记录");
                _probeAngleRetryCount = 0;
                return FsmReturnCode.Next;
            }

            // CH3=台厚：合理则归档；归零≈0 可不记台厚，差分仍用当前 CH3
            if (sample.Ch4Valid && sample.Ch4 >= ProbeSampleValidation.MinTableThickArchiveUm)
            {
                ctx.TableThickSamples.Add(sample.Ch4);
                Logs.LogInfo($"[Measure R{round}] {label} 台厚(CH3)={sample.Ch4:F2} 已归档");
            }
            else if (sample.Ch4Valid)
                Logs.LogInfo($"[Measure R{round}] {label} 台厚(CH3)={sample.Ch4:F2} 近归零，不计入台厚样本（差分仍用）");
            else
                Logs.LogWarning($"[Measure R{round}] {label} 台厚(CH3) 无效={sample.Ch4:F2}");

            void TryAdd(double thick, string name)
            {
                if (ProbeSampleValidation.IsPlausibleThick(thick, recipe))
                {
                    ctx.BatchData.Add(thick);
                    _lastAngleThicknesses.Add(thick);
                }
                else
                    Logs.LogWarning($"[Measure R{round}] {label} {name}={thick:F2} 丢弃");
            }

            TryAdd(sample.Thick1, "片1");
            TryAdd(sample.Thick2, "片2");
            TryAdd(sample.Thick3, "片3");

            Logs.LogInfo(
                $"[Measure R{round}] {label} 通道0={sample.Ch1:F2} 通道1={sample.Ch2:F2} 通道2={sample.Ch3:F2} 通道3(台厚)={sample.Ch4:F2} " +
                $"片厚0={sample.Thick1:F2} 片厚1={sample.Thick2:F2} 片厚2={sample.Thick3:F2} 有效={_lastAngleThicknesses.Count}/3");

            if (_lastAngleThicknesses.Count == 0)
            {
                var reason = sample.Ch4 > sample.Ch1 && sample.Ch4 > sample.Ch2 && sample.Ch4 > sample.Ch3
                    ? "通道3大于通道0~2"
                    : "三片厚均无效";
                return SkipProbeAngleSample(label, $"无有效片厚（{reason}）");
            }

            _probeAngleRetryCount = 0;
            return FsmReturnCode.Next;
        }

        /// <summary>Demo/空跑：合成三片厚与假台厚 CH3；R1 优先用配方 OriginThick。</summary>
        private ProbeAngleSample CreateDemoAngleSample(int angleIndex)
        {
            var recipe = Prm.Recipe;
            double baseThick;
            switch (_device.MeasureContext.Round)
            {
                case 1:
                    baseThick = recipe?.OriginThick > 0 ? recipe.OriginThick : 915;
                    break;
                case 2:
                    baseThick = ResolveShortcutMeasureThick(2, recipe, _device.MeasureContext);
                    if (baseThick <= 0)
                        baseThick = 715;
                    break;
                case 3:
                    baseThick = ResolveShortcutMeasureThick(3, recipe, _device.MeasureContext);
                    if (baseThick <= 0)
                        baseThick = 615;
                    break;
                default:
                {
                    var ctx = _device.MeasureContext;
                    baseThick = ctx.TargetThick > 0 ? ctx.TargetThick : 605;
                    break;
                }
            }

            // 假台厚（与 TouchZ 标定无关）
            const double demoTableThick = 800;
            var jitter = (angleIndex % 3) * 0.5;

            return new ProbeAngleSample
            {
                Ch4 = demoTableThick,
                Ch1 = demoTableThick + baseThick + jitter,
                Ch2 = demoTableThick + baseThick + jitter + 0.3,
                Ch3 = demoTableThick + baseThick + jitter - 0.2,
                Thick1 = baseThick + jitter,
                Thick2 = baseThick + jitter + 0.3,
                Thick3 = baseThick + jitter - 0.2
            };
        }

        #endregion

        #region Process

        /// <summary>工艺段序号 → 日志前缀（1st/2nd/3rd）。</summary>
        private static string ProcessStageLabel(int stage)
            => stage == 1 ? "1st" : stage == 2 ? "2nd" : "3rd";

        /// <summary>2nd/3rd：测高后开齐三清洗阀、等水、主轴正转，再接改速（不重跑 Origin）。1st 重磨同构。</summary>
        private FsmReturnCode Process_RestoreGrindCoolant(int stage)
        {
            var label = ProcessStageLabel(stage);
            if (SkipDemoMotion)
            {
                Logs.LogInfo($"[OperationFsm] Demo 空跑 {label}Grind 恢复加工冷却");
                return FsmReturnCode.Next;
            }

            var recipe = Prm.Recipe;
            double wheelRpm;
            if (stage == 1)
                wheelRpm = recipe?.FirstWheelSpeed ?? 1000;
            else if (stage == 2)
                wheelRpm = recipe?.SecondWheelSpeed ?? 1000;
            else
                wheelRpm = recipe?.ThirdWheelSpeed ?? 1000;

            if (SkipWaterPath && !_grindResumeValvesComplete)
            {
                LogSkipWaterPath($"{label}Grind 跳过恢复冷却开阀与等水");
                _grindResumeValvesComplete = true;
                _grindResumeWaterComplete = true;
            }

            if (!_grindResumeValvesComplete)
            {
                if (_grindResumeValveIndex >= GrindResumeCoolantValves.Length)
                {
                    _grindResumeValvesComplete = true;
                    _grindResumeValveIndex = 0;
                    _grindResumeValveSent = false;
                    return FsmReturnCode.Continue;
                }

                var valve = GrindResumeCoolantValves[_grindResumeValveIndex];
                if (!_grindResumeValveSent)
                {
                    Logs.LogInfo($"[OperationFsm] {label}Grind 恢复加工冷却 开阀: {valve}");
                    if (!_device.CylinderSync.BeginExtend(valve))
                        return FailChain($"{label}Grind 恢复加工冷却开阀失败: {valve}");
                    _grindResumeValveSent = true;
                    return FsmReturnCode.Continue;
                }

                if (!_device.CylinderSync.PollComplete(out var valveTimedOut))
                {
                    if (valveTimedOut)
                    {
                        _grindResumeValveSent = false;
                        return FailChain($"{label}Grind 恢复加工冷却开阀超时: {valve}");
                    }
                    return FsmReturnCode.Continue;
                }

                _grindResumeValveSent = false;
                _grindResumeValveIndex++;
                return FsmReturnCode.Continue;
            }

            if (!_grindResumeWaterComplete)
            {
                var resumeStep = $"{label}Grind 恢复加工冷却";
                if (!_grindResumeWaterWaitStarted)
                {
                    _grindResumeWaterWaitStarted = true;
                    _grindResumeWaterWaitStartUtc = DateTime.UtcNow;
                    _grindResumeWaterSnapshotUtc = DateTime.UtcNow;
                    Logs.LogInfo(
                        $"[OperationFsm] {resumeStep} 等水流量，超时={GeneralCleaningWaterTimeoutMs}ms " +
                        FormatWaterCircuitSnapshot(WaterWaitTargetHasWater));
                    return FsmReturnCode.Continue;
                }

                var waterOk = !_device.ControlCard.IOEntity[DI.GeneralCleaningWaterDetection].Value;
                if (waterOk)
                {
                    var elapsed = (DateTime.UtcNow - _grindResumeWaterWaitStartUtc).TotalMilliseconds;
                    Logs.LogInfo(
                        $"[OperationFsm] {resumeStep} 水流量到达，耗时={elapsed:F0}ms " +
                        FormatWaterCircuitSnapshot(WaterWaitTargetHasWater));
                    _grindResumeWaterWaitStarted = false;
                    _grindResumeWaterComplete = true;
                    return FsmReturnCode.Continue;
                }

                if ((DateTime.UtcNow - _grindResumeWaterWaitStartUtc).TotalMilliseconds > GeneralCleaningWaterTimeoutMs)
                {
                    _grindResumeWaterWaitStarted = false;
                    _grindResumeWaterSnapshotUtc = default;
                    return FailChain(
                        $"{resumeStep}等水流量超时（{GeneralCleaningWaterTimeoutMs}ms）" +
                        FormatWaterCircuitSnapshot(WaterWaitTargetHasWater));
                }

                TryLogWaterWaitSnapshot(resumeStep, WaterWaitTargetHasWater, ref _grindResumeWaterSnapshotUtc);
                return FsmReturnCode.Continue;
            }

            if (!_grindResumeSpindleStarted)
            {
                Logs.LogInfo($"[OperationFsm] {label}Grind 恢复加工冷却 主轴正转 rpm={wheelRpm:F0}");
                if (!_device.InverterSync.BeginRunForward(wheelRpm, InventerFrequencyTimeoutMs))
                    return FailChain($"{label}Grind 恢复加工冷却主轴正转发令失败 rpm={wheelRpm:F0}");
                _grindResumeSpindleStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.InverterSync.PollFrequencyReached(out var spindleTimedOut))
            {
                if (spindleTimedOut)
                {
                    _grindResumeSpindleStarted = false;
                    return FailChain($"{label}Grind 恢复加工冷却主轴频率到达超时（{InventerFrequencyTimeoutMs}ms）");
                }
                return FsmReturnCode.Continue;
            }

            ResetGrindResumeFlags();
            Logs.LogInfo($"[OperationFsm] {label}Grind 恢复加工冷却完成 rpm={wheelRpm:F0}");
            return FsmReturnCode.Next;
        }

        /// <summary>清零 2nd/3rd Grind 恢复相位标志。</summary>
        private void ResetGrindResumeFlags()
        {
            _grindResumeValvesComplete = false;
            _grindResumeValveIndex = 0;
            _grindResumeValveSent = false;
            _grindResumeWaterWaitStarted = false;
            _grindResumeWaterWaitStartUtc = default;
            _grindResumeWaterSnapshotUtc = default;
            _grindResumeWaterComplete = false;
            _grindResumeSpindleStarted = false;
        }

        /// <summary>1st/2nd/3rd：转台连续转（三清洗阀已在恢复冷却步打开）。</summary>
        private FsmReturnCode Process_ChangeSpeed(int stage)
        {
            var label = ProcessStageLabel(stage);
            if (SkipDemoMotion)
            {
                Logs.LogInfo($"[OperationFsm] Demo 空跑 {label}Grind 改速");
                return FsmReturnCode.Next;
            }

            var recipe = Prm.Recipe;
            double tableSpeed;
            if (stage == 1)
                tableSpeed = recipe?.FirstTableSpeed ?? 200;
            else if (stage == 2)
                tableSpeed = recipe?.SecondTableSpeed ?? 200;
            else
                tableSpeed = recipe?.ThirdTableSpeed ?? 200;

            Logs.LogInfo($"[OperationFsm] {label}Grind 改速 TableSpeed={tableSpeed:F0}（转台连续转，清洗阀已在恢复冷却打开）");
            if (!_device.Motion.BeginMoveContinue(AxisType.Table, tableSpeed, MoveDirection.正向))
                return FailMotionChain($"{label}Grind 转台连续转失败");
            Logs.LogInfo($"[OperationFsm] {label}Grind 改速完成");
            return FsmReturnCode.Next;
        }

        /// <summary>1st Rapid 用 RapidZ；2nd/3rd 用 Gap 模型 RapidZ2/3。</summary>
        private FsmReturnCode Process_ApproachRapid(int stage)
        {
            var label = ProcessStageLabel(stage);
            if (SkipDemoMotion)
            {
                Logs.LogInfo($"[OperationFsm] Demo 空跑 {label}Grind Rapid");
                return FsmReturnCode.Next;
            }

            var gate = EnsureStageApproachReady(stage, "Rapid");
            if (gate != null)
                return gate.Value;

            var ctx = _device.MeasureContext;
            double target;
            if (stage == 1)
                target = ctx.RapidZ;
            else if (stage == 2)
                target = ctx.RapidZ2;
            else
                target = ctx.RapidZ3;
            var recipeSpeed = Prm.Recipe?.RapidMoveSpeed ?? 1000;
            var setSpeed = recipeSpeed;
            var step = $"{label}Grind Rapid";

            if (!_processWheelMoveSent)
            {
                Logs.LogInfo(
                    $"[OperationFsm] {step} 发令 target={target:F1} RapidMoveSpeed={recipeSpeed:F1} μm/s setSpeed={setSpeed:F0}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, target, setSpeed))
                    return FailChain($"{step} Wheel 移动命令失败 target={target:F1}");
                _processWheelMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _processWheelMoveSent = false;
                    return FailMotionChain($"{step} Wheel 移动失败 target={target:F1}");
                }
                return FsmReturnCode.Continue;
            }

            _processWheelMoveSent = false;
            Logs.LogInfo($"[OperationFsm] {step} 到位 target={target:F1}");
            return FsmReturnCode.Next;
        }

        /// <summary>1st Safety 用 SafetyZ；2nd/3rd 用 Gap 模型 SafetyZ2/3。</summary>
        private FsmReturnCode Process_ApproachSafety(int stage)
        {
            var label = ProcessStageLabel(stage);
            if (SkipDemoMotion)
            {
                Logs.LogInfo($"[OperationFsm] Demo 空跑 {label}Grind Safety");
                return FsmReturnCode.Next;
            }

            var gate = EnsureStageApproachReady(stage, "Safety");
            if (gate != null)
                return gate.Value;

            var ctx = _device.MeasureContext;
            double target;
            double speed;
            if (stage == 1)
            {
                target = ctx.SafetyZ;
                speed = Prm.Recipe?.FirstSafetyGapSpeed ?? 0;
            }
            else if (stage == 2)
            {
                target = ctx.SafetyZ2;
                speed = Prm.Recipe?.SecondSafetyGapSpeed ?? 0;
            }
            else
            {
                target = ctx.SafetyZ3;
                speed = Prm.Recipe?.ThirdSafetyGapSpeed ?? 0;
            }
            var step = $"{label}Grind Safety";

            if (speed <= 0)
                return FailChain($"{step} 失败：SafetyGapSpeed≤0 ({speed:F1})");

            if (!_processWheelMoveSent)
            {
                Logs.LogInfo($"[OperationFsm] {step} 发令 target={target:F1} SafetyGapSpeed={speed:F1}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, target, speed))
                    return FailChain($"{step} Wheel 移动命令失败 target={target:F1}");
                _processWheelMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _processWheelMoveSent = false;
                    return FailMotionChain($"{step} Wheel 移动失败 target={target:F1}");
                }
                return FsmReturnCode.Continue;
            }

            _processWheelMoveSent = false;
            Logs.LogInfo($"[OperationFsm] {step} 到位 target={target:F1}");
            return FsmReturnCode.Next;
        }

        /// <summary>Grind 进给到 FirstZ/SecondZ/ThirdZ。</summary>
        private FsmReturnCode Process_GrindFeed(int stage)
        {
            var label = ProcessStageLabel(stage);
            if (SkipDemoMotion)
            {
                Logs.LogInfo($"[OperationFsm] Demo 空跑 {label}Grind 进给");
                return FsmReturnCode.Next;
            }

            var pre = EnsurePreallocationDone($"{label}Grind");
            if (pre != null)
                return pre.Value;

            var ctx = _device.MeasureContext;
            double target;
            double speed;
            var step = $"{label}Grind";
            if (stage == 1)
            {
                target = ctx.FirstZ;
                speed = Prm.Recipe?.FirstFeedSpeed ?? 1000;
                var posGate = FailIfInvalidPosition(
                    ctx.RapidZ > 0 && ctx.SafetyZ > ctx.RapidZ && ctx.FirstZ > ctx.SafetyZ,
                    $"{step} 1stGrind",
                    $"{step} 失败：位点非法 RapidZ={ctx.RapidZ:F1} SafetyZ={ctx.SafetyZ:F1} FirstZ={ctx.FirstZ:F1}");
                if (posGate != null)
                    return posGate.Value;
            }
            else if (stage == 2)
            {
                target = ctx.SecondZ;
                speed = Prm.Recipe?.SecondFeedSpeed ?? 1000;
            }
            else
            {
                target = ctx.ThirdZ;
                speed = Prm.Recipe?.ThirdFeedSpeed ?? 1000;
            }

            if (speed <= 0)
                return FailChain($"{step} 失败：FeedSpeed≤0 ({speed:F1})");

            if (!_processWheelMoveSent)
            {
                Logs.LogInfo($"[OperationFsm] {step} 进给发令 target={target:F1} FeedSpeed={speed:F1}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, target, speed))
                    return FailChain($"{step} Wheel 移动命令失败 target={target:F1}");
                _processWheelMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _processWheelMoveSent = false;
                    return FailMotionChain($"{step} Wheel 移动失败 target={target:F1}");
                }
                return FsmReturnCode.Continue;
            }

            _processWheelMoveSent = false;
            Logs.LogInfo($"[OperationFsm] {step} 进给到位 target={target:F1}");
            return FsmReturnCode.Next;
        }

        /// <summary>SparkOut 光整计时（秒，配方 First/Second/ThirdSparkOut）。</summary>
        private FsmReturnCode Process_SparkOutTimer(int stage)
        {
            var label = ProcessStageLabel(stage);
            double timeSec;
            if (stage == 1)
                timeSec = Prm.Recipe?.FirstSparkOut ?? 20;
            else if (stage == 2)
                timeSec = Prm.Recipe?.SecondSparkOut ?? 20;
            else
                timeSec = Prm.Recipe?.ThirdSparkOut ?? 20;

            if (timeSec < 0)
                timeSec = 0;

            if (SkipDemoMotion)
            {
                Logs.LogInfo($"[OperationFsm] Demo 空跑 {label}SparkOut 计时 timeSec={timeSec:F1}");
                return FsmReturnCode.Next;
            }

            if (!_processSparkOutTimerStarted)
            {
                Logs.LogInfo($"[OperationFsm] {label}SparkOut 计时开始 timeSec={timeSec:F1}");
                _processSparkOutTimerStarted = true;
                _processSparkOutStartUtc = DateTime.UtcNow;
                if (timeSec <= 0)
                {
                    _processSparkOutTimerStarted = false;
                    return FsmReturnCode.Next;
                }
                return FsmReturnCode.Continue;
            }

            if ((DateTime.UtcNow - _processSparkOutStartUtc).TotalSeconds < timeSec)
                return FsmReturnCode.Continue;

            _processSparkOutTimerStarted = false;
            Logs.LogInfo($"[OperationFsm] {label}SparkOut 计时结束 timeSec={timeSec:F1}");
            return FsmReturnCode.Next;
        }

        /// <summary>SparkOut 段内 Escape：Wheel 退刀到 GrindZ − EscapeCutDis。</summary>
        private FsmReturnCode Process_SparkOutEscape(int stage)
        {
            var label = ProcessStageLabel(stage);
            if (SkipDemoMotion)
            {
                Logs.LogInfo($"[OperationFsm] Demo 空跑 {label}Escape");
                return FsmReturnCode.Next;
            }

            var pre = EnsurePreallocationDone($"{label}SparkOut Escape");
            if (pre != null)
                return pre.Value;

            var ctx = _device.MeasureContext;
            var grindZ = stage == 1 ? ctx.FirstZ : stage == 2 ? ctx.SecondZ : ctx.ThirdZ;
            var escapeDis = GetRecipeGaps(Prm.Recipe).EscapeDis;
            var target = grindZ - escapeDis;
            var speed = Prm.Recipe?.EscapeCutSpeed ?? 1;
            if (speed <= 0)
                return FailChain($"{label}Escape 失败：EscapeCutSpeed≤0 ({speed:F1})");
            if (!(target > 0 && target < grindZ))
            {
                return FailChain(
                    $"{label}Escape 失败：EscapeZ 非法 grindZ={grindZ:F1} target={target:F1} EscapeCutDis={escapeDis:F1}");
            }

            if (!_processWheelMoveSent)
            {
                Logs.LogInfo(
                    $"[OperationFsm] {label}Escape 发令 grindZ={grindZ:F1} target={target:F1} " +
                    $"EscapeCutDis={escapeDis:F1} EscapeCutSpeed={speed:F1}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, target, speed))
                    return FailChain($"{label}Escape Wheel 移动命令失败 target={target:F1}");
                _processWheelMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _processWheelMoveSent = false;
                    return FailMotionChain($"{label}Escape Wheel 移动失败 target={target:F1}");
                }
                return FsmReturnCode.Continue;
            }

            _processWheelMoveSent = false;
            Logs.LogInfo($"[OperationFsm] {label}Escape 到位 target={target:F1}");
            return FsmReturnCode.Next;
        }

        /// <summary>SparkOut：Escape 后 Wheel 到 OMMPos（未标定则回零点）。</summary>
        private FsmReturnCode Process_SparkOutMoveWheelOmmPos(object arg)
        {
            if (SkipDemoMotion)
            {
                Logs.LogInfo("[OperationFsm] Demo 空跑 SparkOut Wheel→OMMPos");
                return FsmReturnCode.Next;
            }

            if (!_measureWheelOmmSent)
            {
                var ommPos = _device.SystemConfigManager.WheelAxisParams?.OMMPos ?? 0;
                var target = ommPos > 0 ? ommPos : 0;
                if (!(ommPos > 0))
                {
                    Logs.LogWarning(
                        $"[OperationFsm] SparkOut OMMPos 未标定({ommPos:F1})，Wheel 回零点 target=0");
                }

                var recipeSpeed = Prm.Recipe?.RapidMoveSpeed ?? 1000;
                Logs.LogInfo(
                    $"[OperationFsm] SparkOut Wheel→OMMPos OMMPos={ommPos:F1} target={target:F1} " +
                    $"RapidMoveSpeed={recipeSpeed:F1} μm/s setSpeed={recipeSpeed:F0}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, target, recipeSpeed))
                    return FailChain($"SparkOut Wheel到OMMPos 命令失败 target={target:F1}");
                _measureWheelOmmSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _measureWheelOmmSent = false;
                    return FailMotionChain("SparkOut Wheel到OMMPos 移动失败");
                }
                return FsmReturnCode.Continue;
            }

            _measureWheelOmmSent = false;
            Logs.LogInfo("[OperationFsm] SparkOut Wheel OMMPos 到位");
            return FsmReturnCode.Next;
        }

        /// <summary>SparkOut：停转台（对齐旧 StopAxis）。</summary>
        private FsmReturnCode Process_SparkOutStopTable(object arg)
        {
            if (SkipDemoMotion)
            {
                Logs.LogInfo("[OperationFsm] Demo 空跑 SparkOut 停转台");
                return FsmReturnCode.Next;
            }

            if (!_processTableStopped)
            {
                Logs.LogInfo("[OperationFsm] SparkOut 停转台");
                _device.ControlCard.StopAxisAsync(AxisType.Table).GetAwaiter().GetResult();
                _processTableStopped = true;
                return FsmReturnCode.Continue;
            }

            _processTableStopped = false;
            return FsmReturnCode.Next;
        }

        /// <summary>SparkOut：OMM 到位后停主轴（测高安全前置）。</summary>
        private FsmReturnCode Process_SparkOutStopSpindle(object arg)
        {
            if (SkipDemoMotion)
            {
                Logs.LogInfo("[OperationFsm] Demo 空跑 SparkOut 停主轴");
                return FsmReturnCode.Next;
            }

            if (!_processSparkOutSpindleStarted)
            {
                Logs.LogInfo("[OperationFsm] SparkOut 停主轴");
                if (!_device.InverterSync.BeginFreeStop(waitStopped: true))
                    return FailChain("SparkOut 停主轴发令失败");
                _processSparkOutSpindleStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.InverterSync.PollStopped(out var timedOut))
            {
                if (timedOut)
                {
                    _processSparkOutSpindleStarted = false;
                    return FailChain("SparkOut 停主轴超时");
                }
                return FsmReturnCode.Continue;
            }

            _processSparkOutSpindleStarted = false;
            Logs.LogInfo("[OperationFsm] SparkOut 主轴已停");
            return FsmReturnCode.Next;
        }

        /// <summary>SparkOut：关转台清洗阀。</summary>
        private FsmReturnCode Process_SparkOutCloseValve(object arg)
        {
            if (SkipWaterPath)
            {
                LogSkipWaterPath("SparkOut 关转台清洗阀");
                return FsmReturnCode.Next;
            }

            if (!_processSparkOutValveSent)
            {
                Logs.LogInfo("[OperationFsm] SparkOut 关转台清洗阀");
                if (!_device.CylinderSync.BeginRetract(CylinderType.TurntableCleaningValve_Sol))
                    return FailChain("SparkOut 关转台清洗阀发令失败");
                _processSparkOutValveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.CylinderSync.PollComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _processSparkOutValveSent = false;
                    return FailChain("SparkOut 关转台清洗阀超时");
                }
                return FsmReturnCode.Continue;
            }

            _processSparkOutValveSent = false;
            Logs.LogInfo("[OperationFsm] SparkOut 转台清洗阀已关");
            return FsmReturnCode.Next;
        }

        /// <summary>SparkOut：转台回零（对齐旧 TableZeroAsync）。</summary>
        private FsmReturnCode Process_SparkOutTableZero(object arg)
        {
            if (SkipDemoMotion)
            {
                Logs.LogInfo("[OperationFsm] Demo 空跑 SparkOut TableZero");
                return FsmReturnCode.Next;
            }

            if (!_processTableHomed)
            {
                Logs.LogInfo("[OperationFsm] SparkOut TableZero 发令");
                if (!_device.ControlCard.MoveToZeroAsync(AxisType.Table).GetAwaiter().GetResult())
                    return FailChain("SparkOut TableZero 回零失败");
                _processTableHomed = true;
                _processTableHomePollStartedUtc = DateTime.UtcNow;
                return FsmReturnCode.Continue;
            }

            if (_device.ControlCard.GetMachinbeState(AxisType.Table) != 4)
            {
                if ((DateTime.UtcNow - _processTableHomePollStartedUtc).TotalMilliseconds > TableHomeConfirmTimeoutMs)
                {
                    _processTableHomed = false;
                    return FailChain($"SparkOut TableZero 状态确认超时（{TableHomeConfirmTimeoutMs}ms）");
                }
                return FsmReturnCode.Continue;
            }

            _processTableHomed = false;
            Logs.LogInfo("[OperationFsm] SparkOut TableZero 完成");
            return FsmReturnCode.Next;
        }

        /// <summary>3rdSparkOut 完成：正常进 4thMeasure；StopAfterEscape 试跑则 Wear4 判定后关阀下料。</summary>
        private FsmReturnCode SparkOut3_CompleteOrStopAfterEscape()
        {
            if (!Prm.StopAfterEscape)
                return Goto("4thMeasure", "轮次准备");

            if (!_escapeWear4Judged)
            {
                var wear4 = EffectiveWearForProcess(ComputeWear4DeltaAtEscape(), "Wear4 Escape");
                if (!BypassGrindPassGate)
                    TryPersistWear4AtEscape();
                var maxLimit = Prm.Recipe?.Wear4MaxLimit ?? 0;
                var passGate = EvaluateGrindPass(3, wear4, maxLimit, "Wear4 Escape");
                if (passGate != null)
                    return passGate.Value;

                if (_pendingGrindRetryStage == 3)
                {
                    _pendingGrindRetryStage = 0;
                    _escapeWear4Judged = false;
                    Logs.LogInfo("[磨削及格] Escape Wear4 → 3rdGrind 恢复加工冷却（重磨）");
                    return Goto("3rdGrind", "恢复加工冷却");
                }

                _escapeWear4Judged = true;
            }

            if (SkipWaterPath)
            {
                LogSkipWaterPath("StopAfterEscape 跳过关清洗阀 Goto UnLoading");
                return Goto("UnLoading", "破真空");
            }

            if (_safetyCloseValveIndex < OriginCleaningValvesToClose.Length)
            {
                var valve = OriginCleaningValvesToClose[_safetyCloseValveIndex];
                if (!_safetyCloseValveSent)
                {
                    Logs.LogInfo($"[OperationFsm] StopAfterEscape 关清洗阀: {valve}");
                    if (!_device.CylinderSync.BeginRetract(valve))
                        return FailChain($"StopAfterEscape 关阀失败: {valve}");
                    _safetyCloseValveSent = true;
                    return FsmReturnCode.Continue;
                }

                if (!_device.CylinderSync.PollComplete(out var timedOut))
                {
                    if (timedOut)
                    {
                        _safetyCloseValveSent = false;
                        return FailChain($"StopAfterEscape 关阀超时: {valve}");
                    }
                    return FsmReturnCode.Continue;
                }

                _safetyCloseValveSent = false;
                _safetyCloseValveIndex++;
                return FsmReturnCode.Continue;
            }

            _safetyCloseValveIndex = 0;
            Logs.LogInfo("[OperationFsm] StopAfterEscape：3rdSparkOut 完成，关清洗阀后 Goto UnLoading（不进 4thMeasure）");
            return Goto("UnLoading", "破真空");
        }

        /// <summary>1st/2nd/3rd Approach 入口门禁。</summary>
        private FsmReturnCode? EnsureStageApproachReady(int stage, string subStep)
        {
            var label = ProcessStageLabel(stage);
            var pre = EnsurePreallocationDone($"{label}Grind {subStep}");
            if (pre != null)
                return pre;

            var ctx = _device.MeasureContext;
            FsmReturnCode? gate;
            if (stage == 1)
            {
                gate = FailIfInvalidPosition(
                    ctx.RapidZ > 0 && ctx.RapidZ < ctx.SafetyZ && ctx.SafetyZ < ctx.FirstZ,
                    $"1stGrind {subStep}",
                    $"1stGrind {subStep} 失败：位点非法 RapidZ={ctx.RapidZ:F1} SafetyZ={ctx.SafetyZ:F1} FirstZ={ctx.FirstZ:F1}");
                if (gate != null)
                    return gate;
            }
            else if (stage == 2)
            {
                gate = FailIfInvalidPosition(
                    ctx.RapidZ2 > 0 && ctx.RapidZ2 < ctx.SafetyZ2 && ctx.SafetyZ2 < ctx.SecondZ,
                    $"2ndGrind {subStep}",
                    $"2ndGrind {subStep} 失败：位点非法 RapidZ2={ctx.RapidZ2:F1} SafetyZ2={ctx.SafetyZ2:F1} SecondZ={ctx.SecondZ:F1}");
                if (gate != null)
                    return gate;
            }
            else
            {
                gate = FailIfInvalidPosition(
                    ctx.RapidZ3 > 0 && ctx.RapidZ3 < ctx.SafetyZ3 && ctx.SafetyZ3 < ctx.ThirdZ,
                    $"3rdGrind {subStep}",
                    $"3rdGrind {subStep} 失败：位点非法 RapidZ3={ctx.RapidZ3:F1} SafetyZ3={ctx.SafetyZ3:F1} ThirdZ={ctx.ThirdZ:F1}");
                if (gate != null)
                    return gate;
            }

            return null;
        }

        /// <summary>要求测高1预分配已完成。</summary>
        private FsmReturnCode? EnsurePreallocationDone(string step)
        {
            if (_device.MeasureContext.PreallocationDone)
                return null;
            Logs.LogError($"[OperationFsm] {step} 拒绝：PreallocationDone=false");
            return FailChain($"{step} 失败：尚未预分配");
        }

        #endregion

        #region Origin / Rapid / Safety

        /// <summary>Origin：开水路前将内门（InnerWaterDoor）降到工作位并等到位。</summary>
        private FsmReturnCode Origin_LowerInnerDoor(object arg)
        {
            if (SkipWaterPath)
            {
                LogSkipWaterPath("Origin 内门/水路");
                return FsmReturnCode.Next;
            }

            var doorParams = _device.SystemConfigManager.InnerWaterDoorAxisParams;
            var target = doorParams?.工作位 ?? 0;
            var speed = doorParams?.速度 ?? 0;
            if (speed <= 0)
                return FailChain("Origin 内门降到工作位失败：速度未配置或≤0");

            if (!_originInnerDoorMoved)
            {
                _device.VacuumSync.LogHardwareSnapshot("Origin内门发令前");
                _originInnerDoorPumpSig = _device.VacuumSync.CapturePumpStateSignature();
                Logs.LogInfo("[OperationFsm] Origin 内门发令前：上一工步已开回加工主控阀 MainControlValve，非真空泵");
                Logs.LogInfo($"[OperationFsm] Origin 内门降到工作位 target={target:F1} speed={speed:F1}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.InnerWaterDoor, target, speed))
                    return FailChain("Origin 内门降到工作位命令失败");
                _originInnerDoorMoved = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                _device.VacuumSync.TryLogPumpStateChange("Origin内门移动中", ref _originInnerDoorPumpSig);
                if (timedOut)
                {
                    _device.VacuumSync.LogHardwareSnapshot("Origin内门超时");
                    _originInnerDoorMoved = false;
                    _originInnerDoorPumpSig = 0;
                    return FailMotionChain("Origin 内门降到工作位移动失败");
                }
                return FsmReturnCode.Continue;
            }

            _originInnerDoorMoved = false;
            _originInnerDoorPumpSig = 0;
            _device.VacuumSync.LogHardwareSnapshot("Origin内门到位");
            Logs.LogInfo($"[OperationFsm] Origin 内门已到位（工作位={target:F1}），允许开水路阀");
            return FsmReturnCode.Next;
        }

        /// <summary>Origin：顺序打开转台/面/主轴清洗阀与主控阀（不开吸盘浸润阀）。</summary>
        private FsmReturnCode Origin_OpenCoolantValves(object arg)
        {
            if (SkipWaterPath)
                return FsmReturnCode.Next;

            if (_originValveIndex >= OriginCoolantValves.Length)
            {
                _originValveIndex = 0;
                _originValveCommandSent = false;
                return FsmReturnCode.Next;
            }

            var valve = OriginCoolantValves[_originValveIndex];
            if (!_originValveCommandSent)
            {
                Logs.LogInfo($"[OperationFsm] Origin 开阀: {valve}");
                if (!_device.CylinderSync.BeginExtend(valve))
                    return FailChain($"Origin 开阀失败: {valve}");
                _originValveCommandSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.CylinderSync.PollComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _originValveCommandSent = false;
                    return FailChain($"Origin 开阀超时: {valve}");
                }
                return FsmReturnCode.Continue;
            }

            _originValveCommandSent = false;
            _originValveIndex++;
            return FsmReturnCode.Continue;
        }

        /// <summary>Origin：等待总清洗水流量检测（DI50 为 false 表示有水）。</summary>
        private FsmReturnCode Origin_WaitWaterFlow(object arg)
        {
            if (SkipWaterPath)
                return FsmReturnCode.Next;

            const string originStep = "Origin 等水流量";
            if (!_originWaterWaitStarted)
            {
                _originWaterWaitStarted = true;
                _originWaterWaitStartUtc = DateTime.UtcNow;
                _originWaterSnapshotUtc = DateTime.UtcNow;
                Logs.LogInfo(
                    $"[OperationFsm] Origin 开始等水流量，超时={GeneralCleaningWaterTimeoutMs}ms " +
                    FormatWaterCircuitSnapshot(WaterWaitTargetHasWater));
                return FsmReturnCode.Continue;
            }

            var waterOk = !_device.ControlCard.IOEntity[DI.GeneralCleaningWaterDetection].Value;
            if (waterOk)
            {
                var elapsed = (DateTime.UtcNow - _originWaterWaitStartUtc).TotalMilliseconds;
                Logs.LogInfo(
                    $"[OperationFsm] Origin 水流量到达，耗时={elapsed:F0}ms " +
                    FormatWaterCircuitSnapshot(WaterWaitTargetHasWater));
                _originWaterWaitStarted = false;
                _originWaterSnapshotUtc = default;
                return FsmReturnCode.Next;
            }

            if ((DateTime.UtcNow - _originWaterWaitStartUtc).TotalMilliseconds > GeneralCleaningWaterTimeoutMs)
            {
                _originWaterWaitStarted = false;
                _originWaterSnapshotUtc = default;
                return FailChain(
                    $"Origin 等水流量超时（{GeneralCleaningWaterTimeoutMs}ms）" +
                    FormatWaterCircuitSnapshot(WaterWaitTargetHasWater));
            }

            TryLogWaterWaitSnapshot(originStep, WaterWaitTargetHasWater, ref _originWaterSnapshotUtc);
            return FsmReturnCode.Continue;
        }

        /// <summary>Origin：主轴按 FirstWheelSpeed 正转并等频率到达。</summary>
        private FsmReturnCode Origin_SpindleRun(object arg)
        {
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            var rpm = Prm.Recipe?.FirstWheelSpeed ?? 1000;
            if (!_originSpindleStarted)
            {
                Logs.LogInfo($"[OperationFsm] Origin 主轴正转发令 FirstWheelSpeed={rpm:F0}");
                if (!_device.InverterSync.BeginRunForward(rpm, InventerFrequencyTimeoutMs))
                    return FailChain("Origin 主轴正转发令失败");
                _originSpindleStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.InverterSync.PollFrequencyReached(out var timedOut))
            {
                if (timedOut)
                {
                    _originSpindleStarted = false;
                    return FailChain($"Origin 主轴频率到达超时（{InventerFrequencyTimeoutMs}ms）");
                }
                return FsmReturnCode.Continue;
            }

            _originSpindleStarted = false;
            Logs.LogInfo($"[OperationFsm] Origin 主轴频率已到达 rpm={rpm:F0}");
            return FsmReturnCode.Next;
        }

        /// <summary>Origin：转台按 FirstTableSpeed 正向连续转动（发令即过）。</summary>
        private FsmReturnCode Origin_TableContinue(object arg)
        {
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            var speed = Prm.Recipe?.FirstTableSpeed ?? 100;
            Logs.LogInfo($"[OperationFsm] Origin 转台连续转 FirstTableSpeed={speed:F0} direction=正向");
            if (!_device.Motion.BeginMoveContinue(AxisType.Table, speed, MoveDirection.正向))
                return FailMotionChain("Origin 转台连续转失败");
            return FsmReturnCode.Next;
        }

        /// <summary>Rapid：Wheel 快进到预分配 RapidZ（速度=RapidMoveSpeed μm/s）。</summary>
        private FsmReturnCode Rapid_MoveWheel(object arg)
        {
            if (SkipDemoMotion)
            {
                Logs.LogInfo("[OperationFsm] Demo 空跑 Rapid");
                return FsmReturnCode.Next;
            }

            var gate = EnsurePreallocationReady("Rapid");
            if (gate != null)
                return gate.Value;

            var ctx = _device.MeasureContext;
            var recipeSpeed = Prm.Recipe?.RapidMoveSpeed ?? 1000;
            var setSpeed = recipeSpeed;

            if (!_processWheelMoveSent)
            {
                Logs.LogInfo(
                    $"[OperationFsm] Rapid 发令 RapidZ={ctx.RapidZ:F1} recipe.RapidMoveSpeed={recipeSpeed:F1} μm/s " +
                    $"setSpeed={setSpeed:F0} TouchZ={ctx.TouchZ:F1} T0={ctx.T0:F1} SafetyZ={ctx.SafetyZ:F1}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, ctx.RapidZ, setSpeed))
                    return FailChain("Rapid Wheel 移动命令失败");
                _processWheelMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _processWheelMoveSent = false;
                    return FailMotionChain("Rapid Wheel 移动失败");
                }
                return FsmReturnCode.Continue;
            }

            _processWheelMoveSent = false;
            Logs.LogInfo($"[OperationFsm] Rapid 到位 RapidZ={ctx.RapidZ:F1}");
            return FsmReturnCode.Next;
        }

        /// <summary>Safety：Wheel 慢速到预分配 SafetyZ。</summary>
        private FsmReturnCode Safety_MoveWheel(object arg)
        {
            if (SkipDemoMotion)
            {
                Logs.LogInfo("[OperationFsm] Demo 空跑 Safety");
                return FsmReturnCode.Next;
            }

            var gate = EnsurePreallocationReady("Safety");
            if (gate != null)
                return gate.Value;

            var ctx = _device.MeasureContext;
            var speed = Prm.Recipe?.FirstSafetyGapSpeed ?? 0;
            if (speed <= 0)
                return FailChain($"Safety 失败：FirstSafetyGapSpeed≤0 ({speed:F1})");

            if (!_processWheelMoveSent)
            {
                Logs.LogInfo(
                    $"[OperationFsm] Safety 发令 SafetyZ={ctx.SafetyZ:F1} FirstSafetyGapSpeed={speed:F1} " +
                    $"RapidZ={ctx.RapidZ:F1} TouchZ={ctx.TouchZ:F1} T0={ctx.T0:F1}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, ctx.SafetyZ, speed))
                    return FailChain("Safety Wheel 移动命令失败");
                _processWheelMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _processWheelMoveSent = false;
                    return FailMotionChain("Safety Wheel 移动失败");
                }
                return FsmReturnCode.Continue;
            }

            _processWheelMoveSent = false;
            Logs.LogInfo($"[OperationFsm] Safety 到位 SafetyZ={ctx.SafetyZ:F1}");
            return FsmReturnCode.Next;
        }

        /// <summary>Safety 完成：StopAfterSafety 则关清洗阀并 Goto UnLoading，否则进 Grind。</summary>
        private FsmReturnCode Safety_Complete(object arg)
        {
            if (!Prm.StopAfterSafety)
                return Goto("1stGrind", "Wheel进给FirstZ");

            if (SkipWaterPath)
            {
                LogSkipWaterPath("StopAfterSafety 跳过关清洗阀 Goto UnLoading");
                return Goto("UnLoading", "破真空");
            }

            if (_safetyCloseValveIndex < OriginCleaningValvesToClose.Length)
            {
                var valve = OriginCleaningValvesToClose[_safetyCloseValveIndex];
                if (!_safetyCloseValveSent)
                {
                    Logs.LogInfo($"[OperationFsm] StopAfterSafety 关清洗阀: {valve}");
                    if (!_device.CylinderSync.BeginRetract(valve))
                        return FailChain($"StopAfterSafety 关阀失败: {valve}");
                    _safetyCloseValveSent = true;
                    return FsmReturnCode.Continue;
                }

                if (!_device.CylinderSync.PollComplete(out var timedOut))
                {
                    if (timedOut)
                    {
                        _safetyCloseValveSent = false;
                        return FailChain($"StopAfterSafety 关阀超时: {valve}");
                    }
                    return FsmReturnCode.Continue;
                }

                _safetyCloseValveSent = false;
                _safetyCloseValveIndex++;
                return FsmReturnCode.Continue;
            }

            _safetyCloseValveIndex = 0;
            Logs.LogInfo("[OperationFsm] StopAfterSafety：Safety 到位，关清洗阀后 Goto UnLoading");
            return Goto("UnLoading", "破真空");
        }

        /// <summary>Rapid/Safety 入口：必须已预分配且 1st 位点合法。</summary>
        private FsmReturnCode? EnsurePreallocationReady(string step)
        {
            var done = EnsurePreallocationDone(step);
            if (done != null)
                return done;

            var ctx = _device.MeasureContext;
            var gate = FailIfInvalidPosition(
                ctx.RapidZ > 0 && ctx.SafetyZ > ctx.RapidZ && ctx.TouchZ > ctx.SafetyZ,
                step,
                $"{step} 失败：预分配位点非法 RapidZ={ctx.RapidZ:F1} SafetyZ={ctx.SafetyZ:F1} TouchZ={ctx.TouchZ:F1}");
            if (gate != null)
            {
                if (!BypassMeasureDressGates)
                    Logs.LogError(
                        $"[OperationFsm] {step} 拒绝：位点非法 RapidZ={ctx.RapidZ:F1} SafetyZ={ctx.SafetyZ:F1} TouchZ={ctx.TouchZ:F1}");
                return gate;
            }

            return null;
        }

        #endregion

        #region UnLoading

        private FsmReturnCode Unload_VacuumStop(object arg)
        {
            if (SkipVacuum)
            {
                if (Prm.SkipVacuumProbeMeasure && !Prm.IsHandwareDemoPlatForm)
                    Logs.LogInfo("[OperationFsm] 空跑：跳过 UnLoading 破真空");
                else if (Prm.IsHandwareDemoPlatForm)
                    Logs.LogInfo("[OperationFsm] 台架：跳过 UnLoading 破真空");
                _vacuumStopStarted = false;
                return FsmReturnCode.Next;
            }

            if (!_vacuumStopStarted)
            {
                var op = _device.SystemConfigManager.OperationConfig;
                _device.VacuumSync.BeginBreakAll(
                    op?.VacuumCloseTimeMs ?? 500,
                    op?.VacuumExhaustTimeMs ?? 2000,
                    op?.VacuumOffPioDelayTimeMs ?? 300);
                _vacuumStopStarted = true;
                return FsmReturnCode.Continue;
            }

            if (_device.VacuumSync.HasFailed)
            {
                _vacuumStopStarted = false;
                return FailChain($"Unload 破真空失败: {_device.VacuumSync.FailReason}");
            }

            if (!_device.VacuumSync.PollComplete())
                return FsmReturnCode.Continue;

            _vacuumStopStarted = false;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Unload_StopSpindle(object arg)
        {
            if (!_unloadSpindleStopStarted)
            {
                if (!_device.InverterSync.BeginFreeStop(waitStopped: true))
                    return FailChain("Unload 停止主轴失败");
                _device.ControlCard.StopAxisAsync(AxisType.Table).GetAwaiter().GetResult();
                _unloadSpindleStopStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.InverterSync.PollStopped(out var timedOut))
            {
                if (timedOut)
                    return FailChain("Unload 停主轴超时");
                return FsmReturnCode.Continue;
            }

            _unloadSpindleStopStarted = false;
            return FsmReturnCode.Next;
        }

        /// <summary>Unload Wheel 回等待位：速度取轴卡 RunSpeed。</summary>
        private FsmReturnCode Unload_MoveWheelWait(object arg)
        {
            if (!_unloadWheelMoved)
            {
                var gate = FailIfNonTableAxisUnsafe(AxisType.Wheel, "Unload");
                if (gate.HasValue)
                    return gate.Value;

                var speed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Wheel]?.RunSpeed ?? 0;
                var pos = _device.SystemConfigManager.WheelAxisParams.等待位;
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, pos, speed))
                    return FailChain("Unload Wheel 移动命令失败");
                _unloadWheelMoved = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _unloadWheelMoved = false;
                    return FailMotionChain("Unload Wheel 移动失败");
                }
                return FsmReturnCode.Continue;
            }

            _unloadWheelMoved = false;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Unload_CloseMainValve(object arg)
        {
            if (SkipWaterPath)
                return FsmReturnCode.Next;

            if (!_valveRetracted)
            {
                _device.CylinderSync.BeginRetract(CylinderType.MainControlValve_Sol);
                _valveRetracted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.CylinderSync.PollComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _valveRetracted = false;
                    return FailChain("Unload 主控阀关闭超时");
                }
                return FsmReturnCode.Continue;
            }

            _valveRetracted = false;
            return FsmReturnCode.Next;
        }

        /// <summary>UnLoading：关主控后内门升到等待位；发令前校验主控 DO 已关（低电平有效：DO=True=关）。</summary>
        private FsmReturnCode Unload_RaiseInnerDoor(object arg)
        {
            if (SkipWaterPath)
            {
                LogSkipWaterPath("Unload 内门升等待位");
                return FsmReturnCode.Next;
            }

            var doorParams = _device.SystemConfigManager.InnerWaterDoorAxisParams;
            var target = doorParams?.等待位 ?? 0;
            var speed = doorParams?.速度 ?? 0;
            if (double.IsNaN(target))
                return FailChain("Unload 内门升等待位失败：等待位未配置");
            if (speed <= 0)
                return FailChain("Unload 内门升等待位失败：速度未配置或≤0");

            if (!_unloadInnerDoorMoved)
            {
                Logs.LogInfo(
                    $"[OperationFsm] Unload 内门升等待位前水路 {FormatWaterCircuitSnapshot(WaterWaitTargetNoWater)}");
                if (!IsSolenoidValveClosed(DO.MainControlValve_Sol))
                    return FailChain("Unload 内门升等待位失败：主控阀仍开");

                Logs.LogInfo($"[OperationFsm] Unload 内门升等待位 target={target:F1} speed={speed:F1}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.InnerWaterDoor, target, speed))
                    return FailChain("Unload 内门升等待位命令失败");
                _unloadInnerDoorMoved = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _unloadInnerDoorMoved = false;
                    return FailMotionChain("Unload 内门升等待位移动失败");
                }
                return FsmReturnCode.Continue;
            }

            _unloadInnerDoorMoved = false;
            Logs.LogInfo($"[OperationFsm] Unload 内门已到位（等待位={target:F1}）");
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Unload_PlcEnsureReady(object arg)
        {
            // 下料握手复用相位标志，进入时强制清空（避免沿用上料段状态）
            if (!_plcEnsureReadyDone)
            {
                ClearPlcHandshakePhaseFlags();
                if (!_device.PlcHandler.EnsureReady())
                    return FailChain("Unload PLC就绪失败: " + _device.PlcHandler.FailReason);
                _plcEnsureReadyDone = true;
            }
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Unload_PlcSendUnloadingRequest(object arg)
        {
            if (_plcRequestWritten)
                return FsmReturnCode.Next;
            if (!_device.PlcHandler.WriteOut(OperationSyncPlcHandler.Names.OutUnloadingRequest, true))
                return FailChain("Unload 下料请求写OUT失败: " + _device.PlcHandler.FailReason);
            _plcRequestWritten = true;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Unload_PlcWaitSpinRequest(object arg)
        {
            if (!_plcWaitStarted)
            {
                _device.PlcHandler.BeginWaitInTrue(OperationSyncPlcHandler.Names.InSpinTable);
                _plcWaitStarted = true;
                return FsmReturnCode.Continue;
            }

            if (_device.PlcHandler.HasFailed)
            {
                _plcWaitStarted = false;
                return FailChain("Unload 等转台请求失败: " + _device.PlcHandler.FailReason);
            }

            if (!_device.PlcHandler.PollWaitInTrue())
                return FsmReturnCode.Continue;

            _plcWaitStarted = false;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Unload_PlcSpinTable(object arg)
        {
            var target = Prm.Recipe?.HandlerUnloadingPositionDeg ?? 24.68;
            var speed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Table]?.RunSpeed ?? 10;

            if (!_plcTableMoveStarted)
            {
                Logs.LogInfo($"[OperationFsm] Unload 转台旋转(下料角) target={target:F3}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Table, target, speed))
                    return FailChain("Unload 转台旋转发令失败");
                _plcTableMoveStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _plcTableMoveStarted = false;
                    return FailMotionChain("Unload 转台旋转超时");
                }
                return FsmReturnCode.Continue;
            }

            _plcTableMoveStarted = false;
            if (!_plcSpinOutWritten)
            {
                if (!_device.PlcHandler.WriteOut(OperationSyncPlcHandler.Names.OutSpinTable, true))
                    return FailChain("Unload 写SpinTable失败: " + _device.PlcHandler.FailReason);
                _plcSpinOutWritten = true;
            }

            return FsmReturnCode.Next;
        }

        private FsmReturnCode Unload_PlcWaitUnloadingReady(object arg)
        {
            if (!_plcWaitStarted)
            {
                _device.PlcHandler.BeginWaitInTrue(OperationSyncPlcHandler.Names.InUnloadingReady);
                _plcWaitStarted = true;
                return FsmReturnCode.Continue;
            }

            if (_device.PlcHandler.HasFailed)
            {
                _plcWaitStarted = false;
                return FailChain("Unload 等下料就绪失败: " + _device.PlcHandler.FailReason);
            }

            if (!_device.PlcHandler.PollWaitInTrue())
                return FsmReturnCode.Continue;

            _plcWaitStarted = false;
            if (!_device.PlcHandler.WriteOut(OperationSyncPlcHandler.Names.OutSpinTable, false))
                return FailChain("Unload 清SpinTable失败: " + _device.PlcHandler.FailReason);
            _plcSpinOutWritten = false;
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Unload_PlcMoveUnloadAngle(object arg)
        {
            var target = Prm.Recipe?.HandlerUnloadingPositionDeg ?? 24.68;
            var speed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Table]?.RunSpeed ?? 10;

            if (!_plcTableMoveStarted)
            {
                Logs.LogInfo($"[OperationFsm] Unload 转台下料角 target={target:F3}");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Table, target, speed))
                    return FailChain("Unload 转台下料角发令失败");
                _plcTableMoveStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _plcTableMoveStarted = false;
                    return FailMotionChain("Unload 转台下料角超时");
                }
                return FsmReturnCode.Continue;
            }

            _plcTableMoveStarted = false;
            if (!_plcTableReadyWritten)
            {
                if (!_device.PlcHandler.WriteOut(OperationSyncPlcHandler.Names.OutTableReady, true))
                    return FailChain("Unload 写TableReady失败: " + _device.PlcHandler.FailReason);
                _plcTableReadyWritten = true;
            }

            return FsmReturnCode.Next;
        }

        private FsmReturnCode Unload_PlcServeVacuumOff(object arg)
        {
            if (_plcVacServeStartedUtc == DateTime.MinValue)
            {
                _plcVacServeStartedUtc = DateTime.UtcNow;
                _plcVacActiveCh = 0;
                for (var i = 0; i < _plcVacFinHigh.Length; i++)
                    _plcVacFinHigh[i] = false;
                Logs.LogInfo("[OperationFsm] Unload OPC破真空服务开始");
            }

            if (!_device.PlcHandler.TryReadIn(OperationSyncPlcHandler.Names.InUnloadingComplete, out var unloadDone))
                return FailChain("Unload 读UnloadingComplete失败: " + _device.PlcHandler.FailReason);

            if (_plcVacActiveCh > 0)
            {
                if (_device.VacuumSync.HasFailed)
                    return FailChain("Unload OPC破真空失败: " + _device.VacuumSync.FailReason);

                if (!_device.VacuumSync.PollComplete())
                    return FsmReturnCode.Continue;

                OperationSyncPlcHandler.GetVacuumOffNames(_plcVacActiveCh, out _, out var outFin);
                if (!_device.PlcHandler.WriteOut(outFin, true))
                    return FailChain("Unload 写VacuumOffFinished失败: " + _device.PlcHandler.FailReason);
                _plcVacFinHigh[_plcVacActiveCh] = true;
                _plcVacActiveCh = 0;
            }

            for (var ch = 1; ch <= 3; ch++)
            {
                OperationSyncPlcHandler.GetVacuumOffNames(ch, out var inName, out var outFin);
                if (!_device.PlcHandler.TryReadIn(inName, out var req))
                    return FailChain("Unload 读破真空请求失败: " + _device.PlcHandler.FailReason);

                if (!req && _plcVacFinHigh[ch])
                {
                    if (!_device.PlcHandler.WriteOut(outFin, false))
                        return FailChain("Unload 清VacuumOffFinished失败: " + _device.PlcHandler.FailReason);
                    _plcVacFinHigh[ch] = false;
                }

                if (req && _plcVacActiveCh == 0 && !_plcVacFinHigh[ch])
                {
                    if (_plcTableReadyWritten)
                    {
                        _device.PlcHandler.WriteOut(OperationSyncPlcHandler.Names.OutTableReady, false);
                        _plcTableReadyWritten = false;
                    }

                    if (SkipVacuum)
                    {
                        Logs.LogInfo($"[OperationFsm] Unload 跳过真破真空 ch={ch}，直接 Finished");
                        if (!_device.PlcHandler.WriteOut(outFin, true))
                            return FailChain("Unload 写VacuumOffFinished失败: " + _device.PlcHandler.FailReason);
                        _plcVacFinHigh[ch] = true;
                    }
                    else
                    {
                        var op = _device.SystemConfigManager.OperationConfig;
                        if (!_device.VacuumSync.BeginBreakChannel(
                                ch,
                                op?.VacuumCloseTimeMs ?? 500,
                                op?.VacuumExhaustTimeMs ?? 2000,
                                op?.VacuumOffPioDelayTimeMs ?? 300))
                            return FailChain("Unload BeginBreakChannel失败: " + _device.VacuumSync.FailReason);
                        _plcVacActiveCh = ch;
                        return FsmReturnCode.Continue;
                    }
                }
            }

            if (unloadDone && _plcVacActiveCh == 0)
            {
                _plcVacServeStartedUtc = DateTime.MinValue;
                Logs.LogInfo("[OperationFsm] Unload OPC破真空服务结束(已见UnloadingComplete)");
                return FsmReturnCode.Next;
            }

            var elapsed = (DateTime.UtcNow - _plcVacServeStartedUtc).TotalMilliseconds;
            if (elapsed >= OperationSyncPlcHandler.HandshakeTimeoutMs)
                return FailChain($"Unload OPC破真空服务超时 elapsedMs={(int)elapsed}");

            if (_plcVacSnapshotUtc == DateTime.MinValue ||
                (DateTime.UtcNow - _plcVacSnapshotUtc).TotalMilliseconds >= 5000)
            {
                _plcVacSnapshotUtc = DateTime.UtcNow;
                Logs.LogInfo($"[OperationFsm] Unload OPC破真空服务中 elapsedMs={(int)elapsed} activeCh={_plcVacActiveCh}");
            }

            return FsmReturnCode.Continue;
        }

        private FsmReturnCode Unload_PlcWaitUnloadingComplete(object arg)
        {
            if (!_plcWaitStarted)
            {
                if (_device.PlcHandler.TryReadIn(OperationSyncPlcHandler.Names.InUnloadingComplete, out var done) && done)
                {
                    if (!_device.PlcHandler.ClearUnloadingHandshakeOuts())
                        return FailChain("Unload 清握手OUT失败: " + _device.PlcHandler.FailReason);
                    return FsmReturnCode.Next;
                }

                _device.PlcHandler.BeginWaitInTrue(OperationSyncPlcHandler.Names.InUnloadingComplete);
                _plcWaitStarted = true;
                return FsmReturnCode.Continue;
            }

            if (_device.PlcHandler.HasFailed)
            {
                _plcWaitStarted = false;
                return FailChain("Unload 等下料完成失败: " + _device.PlcHandler.FailReason);
            }

            if (!_device.PlcHandler.PollWaitInTrue())
                return FsmReturnCode.Continue;

            _plcWaitStarted = false;
            if (!_device.PlcHandler.ClearUnloadingHandshakeOuts())
                return FailChain("Unload 清握手OUT失败: " + _device.PlcHandler.FailReason);
            return FsmReturnCode.Next;
        }

        #endregion

        #region Dress

        private string DressStageLabel(int stage) => stage == 2 ? "2nd" : "3rd";

        private FsmReturnCode? DressRunPreFlight(int stage)
        {
            var recipe = Prm.Recipe;
            var sys = _device.SystemConfigManager.SoftwareConfig;
            if (recipe == null)
                return FailChain("[Dress] PreFlight 无配方");

            var gap = recipe.AutoDressSafetyGap;
            var wear = recipe.AutoDressDressWear;

            _dressBaseZ = recipe.DressTouchPositionPersist > 0
                ? recipe.DressTouchPositionPersist
                : sys.DressTouchPosition;
            var src = recipe.DressTouchPositionPersist > 0 ? "Persist" : "SystemConfig";
            _dressApproachZ = _dressBaseZ - gap;
            _dressEndTouchZ = _dressBaseZ - gap + wear;

            FsmReturnCode? gate;

            gate = FailIfInvalidPosition(
                wear > gap,
                "[Dress] PreFlight wear<=gap",
                $"[Dress] PreFlight AutoDressDressWear({wear:F1})须>Gap({gap:F1})");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                sys.DressWheelPosition > 0,
                "[Dress] PreFlight DressWheelPosition",
                $"[Dress] PreFlight DressWheelPosition 非法 ({sys.DressWheelPosition:F1})");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                _dressBaseZ > 0,
                "[Dress] PreFlight base",
                $"[Dress] PreFlight base 非法 ({_dressBaseZ:F1})");
            if (gate != null)
                return gate;

            gate = FailIfInvalidPosition(
                _dressEndTouchZ > _dressApproachZ,
                "[Dress] PreFlight end<=approach",
                $"[Dress] PreFlight end<=approach end={_dressEndTouchZ:F1} approach={_dressApproachZ:F1} Wear={wear:F0} Gap={gap:F0}");
            if (gate != null)
                return gate;

            if (recipe.DressTouchPositionPersist > 0
                && Math.Abs(recipe.DressTouchPositionPersist - sys.DressTouchPosition) > DressPersistSystemWarnDeltaUm)
            {
                Logs.LogWarning(
                    $"[Dress] Persist 与 System DressTouch 偏差>{DressPersistSystemWarnDeltaUm:F0} " +
                    $"Persist={recipe.DressTouchPositionPersist:F1} System={sys.DressTouchPosition:F1}（换磨刀石请清 Persist）");
            }

            Logs.LogInfo(
                $"[Dress] R{stage} base={_dressBaseZ:F1}({src}) Gap={gap:F0} approach={_dressApproachZ:F1} " +
                $"Wear={wear:F0} end={_dressEndTouchZ:F1}");
            return null;
        }

        private FsmReturnCode Process_DressPrepare(int stage)
        {
            _dressStage = stage;
            var label = DressStageLabel(stage);

            if (!_dressPreFlightDone)
            {
                ResetDressPhaseFlags();
                _dressStage = stage;
                _dressPreFlightDone = true;
                var pre = DressRunPreFlight(stage);
                if (pre != null)
                    return pre.Value;
            }

            if (SkipDemoMotion)
            {
                Logs.LogInfo($"[Dress] Demo 空跑 {label}Dress");
                return Dress_Complete(stage);
            }

            if (Prm.DressOnlyTrial)
                return Process_DressPrepareTrialB(stage, label);

            return Process_DressPrepareMainFlow(stage, label);
        }

        /// <summary>主链 Dress 准备：主轴到频 → Wheel→DressWheelPosition（A 流程，不变）。</summary>
        private FsmReturnCode Process_DressPrepareMainFlow(int stage, string label)
        {
            var recipe = Prm.Recipe;
            var wheelRpm = recipe?.AutoDressWheelSpeed ?? 1000;
            if (!_dressSpindleStarted)
            {
                Logs.LogInfo($"[Dress] {label}Dress 主轴修刀转速 rpm={wheelRpm:F0}");
                if (!_device.InverterSync.BeginRunForward(wheelRpm, InventerFrequencyTimeoutMs))
                    return FailChain($"[Dress] {label}Dress 主轴发令失败 rpm={wheelRpm:F0}");
                _dressSpindleStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.InverterSync.PollFrequencyReached(out var spindleTimedOut))
            {
                if (spindleTimedOut)
                {
                    _dressSpindleStarted = false;
                    return FailChain($"[Dress] {label}Dress 主轴频率超时（{InventerFrequencyTimeoutMs}ms）");
                }
                return FsmReturnCode.Continue;
            }

            _dressSpindleStarted = false;

            var sys = _device.SystemConfigManager.SoftwareConfig;
            var dressWheelPos = sys.DressWheelPosition;
            var setSpeed = recipe?.RapidMoveSpeed ?? 1000;

            if (!_dressWheelMoveSent)
            {
                Logs.LogInfo(
                    $"[Dress] {label}Dress Wheel→DressWheelPosition={dressWheelPos:F1} RapidMoveSpeed={setSpeed:F1} μm/s");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, dressWheelPos, setSpeed))
                    return FailChain($"[Dress] {label}Dress Wheel 发令失败 target={dressWheelPos:F1}");
                _dressWheelMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var wheelTimedOut))
            {
                if (wheelTimedOut)
                {
                    _dressWheelMoveSent = false;
                    return FailMotionChain($"[Dress] {label}Dress Wheel 超时 target={dressWheelPos:F1}");
                }
                return FsmReturnCode.Continue;
            }

            _dressWheelMoveSent = false;
            Logs.LogInfo($"[Dress] {label}Dress Wheel 到位 DressWheelPosition={dressWheelPos:F1}");
            return FsmReturnCode.Next;
        }

        /// <summary>独立试跑 B 流程：Wheel→允转位 → 主轴到频 → Wheel→DressWheelPosition。</summary>
        private FsmReturnCode Process_DressPrepareTrialB(int stage, string label)
        {
            var recipe = Prm.Recipe;
            var wheelParams = _device.SystemConfigManager.WheelAxisParams;
            var card = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter;
            var runSpeed = card[AxisType.Wheel]?.RunSpeed ?? 0;

            if (!_dressWheelAllowRotateDone)
            {
                var allowPos = wheelParams.允转位 > 0 ? wheelParams.允转位 : 30000;
                if (wheelParams.允转位 <= 0)
                    Logs.LogWarning($"[Dress] {label}Dress 独立试跑：允转位未配置，fallback={allowPos:F1}");

                if (!_dressWheelMoveSent)
                {
                    Logs.LogInfo($"[Dress] {label}Dress 独立试跑 Wheel→允转位={allowPos:F1} RunSpeed={runSpeed:F0}");
                    if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, allowPos, runSpeed))
                        return FailChain($"[Dress] {label}Dress 允转位发令失败 target={allowPos:F1}");
                    _dressWheelMoveSent = true;
                    return FsmReturnCode.Continue;
                }

                if (!_device.Motion.PollMoveComplete(out var allowTimedOut))
                {
                    if (allowTimedOut)
                    {
                        _dressWheelMoveSent = false;
                        return FailMotionChain($"[Dress] {label}Dress 允转位超时 target={allowPos:F1}");
                    }
                    return FsmReturnCode.Continue;
                }

                _dressWheelMoveSent = false;
                _dressWheelAllowRotateDone = true;
                Logs.LogInfo($"[Dress] {label}Dress 独立试跑 Wheel 允转位到位={allowPos:F1}");
                return FsmReturnCode.Continue;
            }

            var wheelRpm = recipe?.AutoDressWheelSpeed ?? 1000;
            if (!_dressSpindleStarted)
            {
                Logs.LogInfo($"[Dress] {label}Dress 独立试跑 允转位到位后主轴 rpm={wheelRpm:F0}");
                if (!_device.InverterSync.BeginRunForward(wheelRpm, InventerFrequencyTimeoutMs))
                    return FailChain($"[Dress] {label}Dress 主轴发令失败 rpm={wheelRpm:F0}");
                _dressSpindleStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.InverterSync.PollFrequencyReached(out var spindleTimedOut))
            {
                if (spindleTimedOut)
                {
                    _dressSpindleStarted = false;
                    return FailChain($"[Dress] {label}Dress 主轴频率超时（{InventerFrequencyTimeoutMs}ms）");
                }
                return FsmReturnCode.Continue;
            }

            _dressSpindleStarted = false;

            var dressWheelPos = _device.SystemConfigManager.SoftwareConfig.DressWheelPosition;
            var setSpeed = recipe?.RapidMoveSpeed ?? 1000;

            if (!_dressWheelMoveSent)
            {
                Logs.LogInfo(
                    $"[Dress] {label}Dress 独立试跑 Wheel→DressWheelPosition={dressWheelPos:F1} RapidMoveSpeed={setSpeed:F1} μm/s");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, dressWheelPos, setSpeed))
                    return FailChain($"[Dress] {label}Dress Wheel 发令失败 target={dressWheelPos:F1}");
                _dressWheelMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var wheelTimedOut))
            {
                if (wheelTimedOut)
                {
                    _dressWheelMoveSent = false;
                    return FailMotionChain($"[Dress] {label}Dress Wheel 超时 target={dressWheelPos:F1}");
                }
                return FsmReturnCode.Continue;
            }

            _dressWheelMoveSent = false;
            Logs.LogInfo($"[Dress] {label}Dress 独立试跑 Wheel 到位 DressWheelPosition={dressWheelPos:F1}");
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Process_DressApproach(int stage)
        {
            var label = DressStageLabel(stage);
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            var recipe = Prm.Recipe;
            var card = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter;
            var dressRapid = card[AxisType.Dress]?.RunSpeed ?? recipe?.AutoDressDressSpeed ?? 1000;
            var turnSpeed = _device.SystemConfigManager.DressTurnAxisParams?.速度
                ?? card[AxisType.DressTurn]?.RunSpeed ?? 100;

            if (!_dressTurnStarted)
            {
                if (!_device.ControlCard.SetSpeed(AxisType.DressTurn, turnSpeed))
                    return FailChain($"[Dress] {label}Dress DressTurn 设速失败");
                if (!_device.Motion.BeginMoveContinue(AxisType.DressTurn, turnSpeed, MoveDirection.正向))
                    return FailMotionChain($"[Dress] {label}Dress DressTurn 连续转发令失败");
                _dressTurnStarted = true;
                Logs.LogInfo($"[Dress] {label}Dress DressTurn 正转 speed={turnSpeed:F0}");
            }

            if (!_dressApproachMoveSent)
            {
                if (!_device.ControlCard.SetSpeed(AxisType.Dress, dressRapid))
                    return FailChain($"[Dress] {label}Dress Dress 设速失败");
                Logs.LogInfo($"[Dress] {label}Dress Dress→approach={_dressApproachZ:F1} (base-Gap)");
                if (!_device.Motion.BeginMoveAbsolute(AxisType.Dress, _dressApproachZ, dressRapid))
                    return FailChain($"[Dress] {label}Dress Dress 发令失败 target={_dressApproachZ:F1}");
                _dressApproachMoveSent = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.Motion.PollMoveComplete(out var timedOut))
            {
                if (timedOut)
                {
                    _dressApproachMoveSent = false;
                    return FailMotionChain($"[Dress] {label}Dress Dress 接近超时 target={_dressApproachZ:F1}");
                }
                return FsmReturnCode.Continue;
            }

            _dressApproachMoveSent = false;
            Logs.LogInfo($"[Dress] {label}Dress Dress 接近到位 approach={_dressApproachZ:F1}");
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Process_DressCoolant(int stage)
        {
            var label = DressStageLabel(stage);
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            if (Prm.DressOnlyTrial || Prm.SkipProcessWaterAndInnerDoor)
            {
                var reason = Prm.DressOnlyTrial ? "独立试跑" : "SkipProcessWaterAndInnerDoor";
                Logs.LogInfo($"[Dress] {label}Dress 跳过开阀等水（{reason}）");
                return FsmReturnCode.Next;
            }

            if (!_dressValvesComplete)
            {
                if (_dressValveIndex >= DressCoolantValves.Length)
                {
                    _dressValvesComplete = true;
                    _dressValveIndex = 0;
                    _dressValveSent = false;
                    return FsmReturnCode.Continue;
                }

                var valve = DressCoolantValves[_dressValveIndex];
                if (!_dressValveSent)
                {
                    Logs.LogInfo($"[Dress] {label}Dress 开阀 {valve}");
                    if (!_device.CylinderSync.BeginExtend(valve))
                        return FailChain($"[Dress] {label}Dress 开阀失败 {valve}");
                    _dressValveSent = true;
                    return FsmReturnCode.Continue;
                }

                if (!_device.CylinderSync.PollComplete(out var valveTimedOut))
                {
                    if (valveTimedOut)
                    {
                        _dressValveSent = false;
                        return FailChain($"[Dress] {label}Dress 开阀超时 {valve}");
                    }
                    return FsmReturnCode.Continue;
                }

                _dressValveSent = false;
                _dressValveIndex++;
                return FsmReturnCode.Continue;
            }

            if (!_dressWaterComplete)
            {
                var step = $"[Dress] {label}Dress 修刀清洗等水";
                if (!_dressWaterWaitStarted)
                {
                    _dressWaterWaitStarted = true;
                    _dressWaterWaitStartUtc = DateTime.UtcNow;
                    _dressWaterSnapshotUtc = DateTime.UtcNow;
                    var di = _device.ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value;
                    Logs.LogInfo($"{step} 超时={DressCleaningWaterTimeoutMs}ms DI修刀清洗={di}(false=有水)");
                    return FsmReturnCode.Continue;
                }

                var hasWater = !_device.ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value;
                if (hasWater)
                {
                    var elapsed = (DateTime.UtcNow - _dressWaterWaitStartUtc).TotalMilliseconds;
                    Logs.LogInfo($"{step} 到达 耗时={elapsed:F0}ms DI={_device.ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value}");
                    _dressWaterWaitStarted = false;
                    _dressWaterComplete = true;
                    return FsmReturnCode.Continue;
                }

                if ((DateTime.UtcNow - _dressWaterWaitStartUtc).TotalMilliseconds > DressCleaningWaterTimeoutMs)
                {
                    _dressWaterWaitStarted = false;
                    var di = _device.ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value;
                    return FailChain($"{step} 超时（{DressCleaningWaterTimeoutMs}ms）DI修刀清洗={di}");
                }

                TryLogDressWaterSnapshot(step, ref _dressWaterSnapshotUtc);
                return FsmReturnCode.Continue;
            }

            return FsmReturnCode.Next;
        }

        private void TryLogDressWaterSnapshot(string stepLabel, ref DateTime lastLogUtc)
        {
            var now = DateTime.UtcNow;
            if (lastLogUtc != default && (now - lastLogUtc).TotalMilliseconds < WaterWaitSnapshotIntervalMs)
                return;
            lastLogUtc = now;
            var di = _device.ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value;
            Logs.LogInfo($"{stepLabel} 等待中 DI修刀清洗={di}(false=有水)");
        }

        private FsmReturnCode Process_DressFeedSparkOut(int stage)
        {
            var label = DressStageLabel(stage);
            if (SkipDemoMotion)
                return FsmReturnCode.Next;

            var recipe = Prm.Recipe;
            var feedSpeed = recipe?.AutoDress2ndFeedSpeed ?? 1;

            if (!_dressFeedDone)
            {
                if (!_dressFeedMoveSent)
                {
                    if (!_device.ControlCard.SetSpeed(AxisType.Dress, feedSpeed))
                        return FailChain($"[Dress] {label}Dress 进给设速失败");
                    Logs.LogInfo($"[Dress] {label}Dress 进给→end={_dressEndTouchZ:F1} speed={feedSpeed:F1}");
                    if (!_device.Motion.BeginMoveAbsolute(AxisType.Dress, _dressEndTouchZ, feedSpeed))
                        return FailChain($"[Dress] {label}Dress 进给发令失败 end={_dressEndTouchZ:F1}");
                    _dressFeedMoveSent = true;
                    return FsmReturnCode.Continue;
                }

                if (!_device.Motion.PollMoveComplete(out var feedTimedOut))
                {
                    if (feedTimedOut)
                    {
                        _dressFeedMoveSent = false;
                        return FailMotionChain($"[Dress] {label}Dress 进给超时 end={_dressEndTouchZ:F1}");
                    }
                    return FsmReturnCode.Continue;
                }

                _dressFeedDone = true;
                Logs.LogInfo($"[Dress] {label}Dress 进给到位 end={_dressEndTouchZ:F1}");
            }

            var sparkSec = stage == 2
                ? recipe?.SecondSparkOut ?? 20
                : recipe?.ThirdSparkOut ?? 20;

            if (!_dressSparkOutStarted)
            {
                _dressSparkOutStarted = true;
                _dressSparkOutStartUtc = DateTime.UtcNow;
                Logs.LogInfo($"[Dress] {label}Dress SparkOut 计时 {sparkSec}s");
                return FsmReturnCode.Continue;
            }

            if ((DateTime.UtcNow - _dressSparkOutStartUtc).TotalSeconds < sparkSec)
                return FsmReturnCode.Continue;

            _dressSparkOutStarted = false;
            Logs.LogInfo($"[Dress] {label}Dress SparkOut 完成");
            return FsmReturnCode.Next;
        }

        private FsmReturnCode Process_DressRetract(int stage)
        {
            var label = DressStageLabel(stage);
            if (SkipDemoMotion)
                return Dress_Complete(stage);

            if (!Prm.DressOnlyTrial
                && !Prm.SkipProcessWaterAndInnerDoor
                && _dressRetractValveIndex < DressRetractValves.Length)
            {
                var valve = DressRetractValves[_dressRetractValveIndex];
                if (!_dressRetractValveSent)
                {
                    Logs.LogInfo($"[Dress] {label}Dress 关阀 {valve}");
                    if (!_device.CylinderSync.BeginRetract(valve))
                        return FailChain($"[Dress] {label}Dress 关阀发令失败 {valve}");
                    _dressRetractValveSent = true;
                    return FsmReturnCode.Continue;
                }

                if (!_device.CylinderSync.PollComplete(out var valveTimedOut))
                {
                    if (valveTimedOut)
                    {
                        _dressRetractValveSent = false;
                        return FailChain($"[Dress] {label}Dress 关阀超时 {valve}");
                    }
                    return FsmReturnCode.Continue;
                }

                _dressRetractValveSent = false;
                _dressRetractValveIndex++;
                return FsmReturnCode.Continue;
            }

            if (!Prm.DressOnlyTrial
                && !Prm.SkipProcessWaterAndInnerDoor
                && !_dressRetractWaterStopComplete)
            {
                var stopStep = $"[Dress] {label}Dress 修刀清洗水停";
                if (!_dressRetractWaterStopStarted)
                {
                    _dressRetractWaterStopStarted = true;
                    _dressRetractWaterStopStartUtc = DateTime.UtcNow;
                    _dressRetractWaterStopSnapshotUtc = DateTime.UtcNow;
                    var di = _device.ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value;
                    Logs.LogInfo(
                        $"{stopStep} 开始 超时={DressCleaningWaterTimeoutMs}ms DI修刀清洗={di}(false=有水)");
                    return FsmReturnCode.Continue;
                }

                var waterStopped = _device.ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value;
                if (waterStopped)
                {
                    var elapsed = (DateTime.UtcNow - _dressRetractWaterStopStartUtc).TotalMilliseconds;
                    Logs.LogInfo($"{stopStep} 到达 耗时={elapsed:F0}ms");
                    _dressRetractWaterStopStarted = false;
                    _dressRetractWaterStopComplete = true;
                    return FsmReturnCode.Continue;
                }

                if ((DateTime.UtcNow - _dressRetractWaterStopStartUtc).TotalMilliseconds > DressCleaningWaterTimeoutMs)
                {
                    _dressRetractWaterStopStarted = false;
                    var di = _device.ControlCard.IOEntity[DI.DressingToolCleaningFlowAlarm].Value;
                    return FailChain(
                        $"{stopStep}超时（{DressCleaningWaterTimeoutMs}ms）DI修刀清洗={di}");
                }

                TryLogDressWaterSnapshot(stopStep, ref _dressRetractWaterStopSnapshotUtc);
                return FsmReturnCode.Continue;
            }

            if (!_dressTurnStopSent)
            {
                try
                {
                    _device.ControlCard.StopAxisAsync(AxisType.DressTurn).GetAwaiter().GetResult();
                    Logs.LogInfo($"[Dress] {label}Dress DressTurn 已停");
                }
                catch (Exception ex)
                {
                    return FailChain($"[Dress] {label}Dress DressTurn 停止失败: {ex.Message}");
                }

                _dressTurnStopSent = true;
                return FsmReturnCode.Continue;
            }

            var dressWait = _device.SystemConfigManager.DressAxisParams.等待位;
            var dressSpeed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Dress]?.RunSpeed ?? 0;
            if (!_dressRetractDressDone)
            {
                if (!_dressRetractDressSent)
                {
                    Logs.LogInfo($"[Dress] {label}Dress Dress→等待位={dressWait:F1}");
                    if (!_device.Motion.BeginMoveAbsolute(AxisType.Dress, dressWait, dressSpeed))
                        return FailChain($"[Dress] {label}Dress Dress 回等待位发令失败");
                    _dressRetractDressSent = true;
                    return FsmReturnCode.Continue;
                }

                if (!_device.Motion.PollMoveComplete(out var dressTimedOut))
                {
                    if (dressTimedOut)
                    {
                        _dressRetractDressSent = false;
                        return FailMotionChain($"[Dress] {label}Dress Dress 回等待位超时");
                    }
                    return FsmReturnCode.Continue;
                }

                _dressRetractDressDone = true;
                Logs.LogInfo($"[Dress] {label}Dress Dress 回等待位到位={dressWait:F1}");
            }

            var recipe = Prm.Recipe;
            var ctx = _device.MeasureContext;
            double wheelTarget;
            string wheelTag;
            if (Prm.DressOnlyTrial)
            {
                var wheelParams = _device.SystemConfigManager.WheelAxisParams;
                wheelTarget = wheelParams.允转位 > 0 ? wheelParams.允转位 : wheelParams.等待位;
                wheelTag = "允转位";
            }
            else if (stage == 2)
            {
                if (ctx.FirstZ <= 0)
                    return FailChain($"[Dress] {label}Dress 回位失败：FirstZ≤0 ({ctx.FirstZ:F1})");
                wheelTarget = ctx.FirstZ - (recipe?.FirstSafetyGap ?? 0);
                wheelTag = "FirstZ−FirstSafetyGap";
            }
            else
            {
                if (ctx.WearRevision < 1 || ctx.SecondZ <= 0)
                    return FailChain(
                        $"[Dress] {label}Dress 回位失败：须先 Wear2（WearRevision={ctx.WearRevision} SecondZ={ctx.SecondZ:F1}）");
                wheelTarget = ctx.SecondZ - (recipe?.SecondSafetyGap ?? 0);
                wheelTag = "SecondZ−SecondSafetyGap";
            }

            var wheelSpeed = _device.SystemConfigManager.ControlCardConfig.ControlCardParameter[AxisType.Wheel]?.RunSpeed ?? 0;
            if (!_dressRetractWheelDone)
            {
                if (!_dressRetractWheelSent)
                {
                    Logs.LogInfo($"[Dress] {label}Dress Wheel→{wheelTag}={wheelTarget:F1}");
                    if (!_device.Motion.BeginMoveAbsolute(AxisType.Wheel, wheelTarget, wheelSpeed))
                        return FailChain($"[Dress] {label}Dress Wheel 回位发令失败 {wheelTag}={wheelTarget:F1}");
                    _dressRetractWheelSent = true;
                    return FsmReturnCode.Continue;
                }

                if (!_device.Motion.PollMoveComplete(out var wheelTimedOut))
                {
                    if (wheelTimedOut)
                    {
                        _dressRetractWheelSent = false;
                        return FailMotionChain($"[Dress] {label}Dress Wheel 回位超时 {wheelTag}={wheelTarget:F1}");
                    }
                    return FsmReturnCode.Continue;
                }

                _dressRetractWheelDone = true;
                Logs.LogInfo($"[Dress] {label}Dress Wheel 到位 {wheelTag}={wheelTarget:F1}");
            }

            if (!_dressRetractSpindleStopStarted)
            {
                Logs.LogInfo($"[Dress] {label}Dress {wheelTag}到位后停主轴");
                if (!_device.InverterSync.BeginFreeStop(waitStopped: true))
                    return FailChain($"[Dress] {label}Dress 停主轴发令失败");
                _dressRetractSpindleStopStarted = true;
                return FsmReturnCode.Continue;
            }

            if (!_device.InverterSync.PollStopped(out var spindleTimedOut))
            {
                if (spindleTimedOut)
                {
                    _dressRetractSpindleStopStarted = false;
                    return FailChain($"[Dress] {label}Dress 停主轴超时");
                }
                return FsmReturnCode.Continue;
            }

            Logs.LogInfo($"[Dress] {label}Dress 主轴已停");
            return Dress_Complete(stage);
        }

        private FsmReturnCode Dress_Complete(int stage)
        {
            var label = DressStageLabel(stage);

            if (Prm.DressOnlyTrial)
            {
                if (!SkipDemoMotion)
                    TryPersistDressTouch(_dressEndTouchZ);

                ResetDressPhaseFlags();
                Logs.LogInfo($"[Dress] {label}Dress 独立试跑完成");

                if (stage == 2 && Prm.DressOnlyTrialChain23)
                {
                    Logs.LogInfo("[Dress] 独立试跑 2nd 完成 → 衔接 3rdDress.准备");
                    return Goto("3rdDress", "准备");
                }

                return Goto("结束", "退出");
            }

            var recalc = RecalcGrindPositions(stage, true);
            if (recalc != null)
                return recalc.Value;

            if (!SkipDemoMotion)
                TryPersistDressTouch(_dressEndTouchZ);

            _device.NotifyMeasureAllocationChanged();
            ResetDressPhaseFlags();

            Logs.LogInfo($"[Dress] {label}Dress 完成 → {label}Grind");
            return stage == 2
                ? Goto("2ndGrind", "恢复加工冷却")
                : Goto("3rdGrind", "恢复加工冷却");
        }

        /// <summary>联调短路各轮测厚（μm）。</summary>
        private static double ResolveShortcutMeasureThick(
            int round, Application.Recipe.Models.RecipeParameter recipe, OperationMeasureContext ctx)
        {
            if (recipe == null)
                return 0;
            switch (round)
            {
                case 2:
                    return recipe.OriginThick > 0 ? recipe.OriginThick - DryRunGrindRemovalR1 : 0;
                case 3:
                    return ctx.T2 > 0 ? ctx.T2 - DryRunGrindRemovalR2 : 0;
                case 4:
                    return ctx.T3 > 0 ? ctx.T3 - DryRunGrindRemovalR3 : 0;
                default:
                    return ctx.TargetThick > 0 ? ctx.TargetThick : 0;
            }
        }

        /// <summary>第 3 轮磨削偏差：A3-(T3-T4)。</summary>
        private double ComputeWear4Delta(double t4)
        {
            var ctx = _device.MeasureContext;
            if (t4 <= 0 || ctx.T3 <= 0)
                return 0;
            return ctx.A3 - (ctx.T3 - t4);
        }

        /// <summary>StopAfterEscape 无 R4 时推算 Wear4。</summary>
        private double ComputeWear4DeltaAtEscape()
        {
            var ctx = _device.MeasureContext;
            if (ctx.T3 <= 0)
                return 0;
            if (UseOriginThickShortcut)
            {
                var t4Fake = ctx.T3 - DryRunGrindRemovalR3;
                return ctx.A3 - (ctx.T3 - t4Fake);
            }

            return ctx.A3;
        }

        private void TryPersistWear4AfterMeasure(double t4)
        {
            if (_wear4Persisted)
                return;
            TryPersistWheelWearAccumulated(ComputeWear4Delta(t4), "Wear4 R4");
            _wear4Persisted = true;
        }

        private void TryPersistWear4AtEscape()
        {
            if (_wear4Persisted)
                return;
            TryPersistWheelWearAccumulated(ComputeWear4DeltaAtEscape(), "Wear4 Escape");
            _wear4Persisted = true;
        }

        /// <summary>砂轮累计磨损写配方 JSON；仅少磨 delta&gt;0 累加，超限通知 UI。</summary>
        private void TryPersistWheelWearAccumulated(double deltaUm, string reason)
        {
            if (deltaUm <= 0)
            {
                Logs.LogInfo($"[WheelWear] 跳过非正 delta={deltaUm:F1} ({reason})");
                return;
            }

            var usingRec = _device.RecipeService.UsingRecipe;
            var recipe = Prm.Recipe;
            if (recipe == null || usingRec?.Parameters == null)
            {
                Logs.LogError($"[WheelWear] 写盘跳过：无 UsingRecipe ({reason}) delta={deltaUm:F1}");
                return;
            }

            recipe.WheelWearAccumulated += deltaUm;
            usingRec.Parameters.WheelWearAccumulated = recipe.WheelWearAccumulated;
            var total = recipe.WheelWearAccumulated;
            var maxLimit = recipe.WheelWearMaxLimit;

            var fullName = usingRec.RecipeFullName;
            if (string.IsNullOrWhiteSpace(fullName))
            {
                Logs.LogError($"[WheelWear] 写盘跳过：RecipeFullName 为空 ({reason}) delta={deltaUm:F1} 累计={total:F1}");
                return;
            }

            var slash = fullName.IndexOf('/');
            if (slash <= 0 || slash >= fullName.Length - 1)
            {
                Logs.LogError($"[WheelWear] 写盘跳过：RecipeFullName 非法 '{fullName}' ({reason})");
                return;
            }

            var group = fullName.Substring(0, slash);
            var name = fullName.Substring(slash + 1);
            try
            {
                var ok = _device.RecipeService.UpdateRecipeAsync(group, name, usingRec).GetAwaiter().GetResult();
                if (ok)
                {
                    Logs.LogInfo(
                        $"[WheelWear] +{deltaUm:F1} → 累计={total:F1} MaxLimit={maxLimit:F1} ({reason}) recipe={fullName}");
                    if (maxLimit > 0 && total >= maxLimit)
                        _device.NotifyWheelWearLimitExceeded(total, maxLimit);
                }
                else
                    Logs.LogError($"[WheelWear] 写盘失败 recipe={fullName} delta={deltaUm:F1} 累计={total:F1} ({reason})");
            }
            catch (Exception ex)
            {
                Logs.LogError($"[WheelWear] 写盘异常 recipe={fullName} delta={deltaUm:F1}: {ex.Message}");
            }
        }

        /// <summary>少磨及格判定：Wear&gt;MaxLimit 则设重磨 pending 或 FailChain；GrindRetryMax/MaxLimit≤0 跳过。</summary>
        private FsmReturnCode? EvaluateGrindPass(int grindStage, double wear, double maxLimit, string wearLabel)
        {
            if (grindStage < 1 || grindStage > 3)
                return FailChain($"[磨削及格] 非法 grindStage={grindStage}");

            var retryMax = Prm.Recipe?.GrindRetryMax ?? 0;
            if (retryMax <= 0 || maxLimit <= 0)
            {
                Logs.LogInfo(
                    $"[磨削及格] 跳过检查 {wearLabel} Wear={wear:F1} MaxLimit={maxLimit:F1} GrindRetryMax={retryMax}");
                return null;
            }

            if (!(wear > maxLimit))
            {
                Logs.LogInfo($"[磨削及格] 及格 {wearLabel} Wear={wear:F1} MaxLimit={maxLimit:F1}");
                return null;
            }

            var count = _grindRetryCount[grindStage];
            if (count >= retryMax)
            {
                return FailChain(
                    $"[磨削及格] {wearLabel} 超重试停链 Wear={wear:F1} MaxLimit={maxLimit:F1} retry={count}/{retryMax}");
            }

            _grindRetryCount[grindStage] = count + 1;
            _pendingGrindRetryStage = grindStage;
            if (grindStage == 3)
            {
                _wear4Persisted = false;
                _escapeWear4Judged = false;
            }
            ResetGrindResumeFlags();
            _processWheelMoveSent = false;

            var main = grindStage == 1 ? "1stGrind" : grindStage == 2 ? "2ndGrind" : "3rdGrind";
            Logs.LogInfo(
                $"[磨削及格] 不及格重磨 {wearLabel} Wear={wear:F1} MaxLimit={maxLimit:F1} " +
                $"retry={_grindRetryCount[grindStage]}/{retryMax} → {main} 恢复加工冷却");
            return null;
        }

        private void TryPersistDressTouch(double endTouch)
        {
            var usingRec = _device.RecipeService.UsingRecipe;
            var recipe = Prm.Recipe;
            if (recipe == null || usingRec?.Parameters == null)
            {
                Logs.LogError("[Dress] Persist 写盘跳过：无 UsingRecipe");
                return;
            }

            recipe.DressTouchPositionPersist = endTouch;
            usingRec.Parameters.DressTouchPositionPersist = endTouch;

            var fullName = usingRec.RecipeFullName;
            if (string.IsNullOrWhiteSpace(fullName))
            {
                Logs.LogError($"[Dress] Persist 写盘跳过：RecipeFullName 为空 end={endTouch:F1}");
                return;
            }

            var slash = fullName.IndexOf('/');
            if (slash <= 0 || slash >= fullName.Length - 1)
            {
                Logs.LogError($"[Dress] Persist 写盘跳过：RecipeFullName 格式非法 '{fullName}' end={endTouch:F1}");
                return;
            }

            var group = fullName.Substring(0, slash);
            var name = fullName.Substring(slash + 1);
            try
            {
                var ok = _device.RecipeService.UpdateRecipeAsync(group, name, usingRec).GetAwaiter().GetResult();
                if (ok)
                    Logs.LogInfo($"[Dress] Persist={endTouch:F1} 已写 recipe={fullName}");
                else
                    Logs.LogError($"[Dress] Persist 写盘失败 recipe={fullName} end={endTouch:F1}");
            }
            catch (Exception ex)
            {
                Logs.LogError($"[Dress] Persist 写盘异常 recipe={fullName} end={endTouch:F1}: {ex.Message}");
            }
        }

        #endregion

        /// <summary>Sync 移动失败：FailChain 附带 Motion.LastFailDetail。</summary>
        private FsmReturnCode FailMotionChain(string stepLabel)
        {
            var detail = _device.Motion.LastFailDetail;
            var message = string.IsNullOrEmpty(detail) ? stepLabel : $"{stepLabel}: {detail}";
            return FailChain(message);
        }

        /// <summary>真实失败：打日志、Pause 停链、通知 UI 弹窗（避免 Error 后同一步无限重试）。</summary>
        private FsmReturnCode FailChain(string message)
        {
            Logs.LogError(
                $"[OperationFsm] 子步骤失败，主链暂停于 {CurrentMainState}.{CurrentState}: {message}");
            _device.NotifyFsmChainFailed(CurrentMainState, CurrentState, message);
            if (!IsPause)
                IsPause = true;
            return FsmReturnCode.Error;
        }

        /// <summary>电磁阀 DO 是否关：读回低电平有效，Value=True=关、False=开。</summary>
        private bool IsSolenoidValveClosed(DO valve) =>
            _device.ControlCard.IOEntity[valve].Value;

        /// <summary>电磁阀 DO 快照片段：原始值 + 开/关解读。</summary>
        private string FormatSolenoidValveDo(DO valve)
        {
            var raw = _device.ControlCard.IOEntity[valve].Value;
            return $"{raw}({(raw ? "关" : "开")})";
        }

        /// <summary>水路联调快照：DI50 + 主控/转台/面/主轴 DO（含开/关解读）+ 等待目标。</summary>
        private string FormatWaterCircuitSnapshot(string waitTarget)
        {
            var di = _device.ControlCard.IOEntity[DI.GeneralCleaningWaterDetection].Value;
            var interpret = di ? "无水" : "有水";
            var predicate = waitTarget == WaterWaitTargetHasWater ? "!Value" : "Value";
            return
                $"DI50 Value={di} 软件解读={interpret} 等待目标={waitTarget} 判定={predicate} " +
                $"MainControl DO={FormatSolenoidValveDo(DO.MainControlValve_Sol)} " +
                $"Turntable DO={FormatSolenoidValveDo(DO.TurntableCleaningValve_Sol)} " +
                $"Surface DO={FormatSolenoidValveDo(DO.SurfaceCleaningValve_Sol)} " +
                $"Spindle DO={FormatSolenoidValveDo(DO.SpindleCleaningValve_Sol)}";
        }

        /// <summary>等待中 ≥5s 打一条 Info，避免 Continue 刷屏。</summary>
        private void TryLogWaterWaitSnapshot(string stepLabel, string waitTarget, ref DateTime lastLogUtc)
        {
            var now = DateTime.UtcNow;
            if (lastLogUtc != default && (now - lastLogUtc).TotalMilliseconds < WaterWaitSnapshotIntervalMs)
                return;
            lastLogUtc = now;
            Logs.LogInfo($"[OperationFsm] {stepLabel} 等水中 {FormatWaterCircuitSnapshot(waitTarget)}");
        }
    }
}
