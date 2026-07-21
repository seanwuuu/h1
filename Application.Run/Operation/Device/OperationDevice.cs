using Application.PLC.Interfaces;
using Application.Run.Operation.Sync;
using Application.Run.Operation.WorkFlow;
using Application.Recipe.Services;
using Application.Share.Config;
using Hardware.ControlCard.Base;
using Hardware.Cylinder.Services;
using Hardware.Inventer.Base;
using Hardware.Probe.Services;
using Logger;
using System;
using Tensun.DeviceControl.Base;

namespace Application.Run.Operation.Device
{
    /// <summary>Operation 主设备：聚合 Sync 层与单脚本 OperationFsm。</summary>
    public sealed class OperationDevice : OperationDeviceBase<OperationPrm>
    {
        public IControlCard ControlCard { get; }
        public ICylinderManager CylinderManager { get; }
        public IInventerService InventerService { get; }
        public IProbeService ProbeService { get; }
        public ISystemConfigManager SystemConfigManager { get; }
        public IRecipeService RecipeService { get; }
        /// <summary>OPC UA PLC 服务。</summary>
        public IPlcService PlcService { get; }

        public OperationSyncMotion Motion { get; }
        public OperationSyncCylinder CylinderSync { get; }
        public OperationSyncProbe ProbeSync { get; }
        /// <summary>主轴变频器同步（停转 / 转速轮询）。</summary>
        public OperationSyncInverter InverterSync { get; }
        /// <summary>三路真空建/破同步。</summary>
        public OperationSyncVacuum VacuumSync { get; }
        /// <summary>OPC 上下料握手同步。</summary>
        public OperationSyncPlcHandler PlcHandler { get; }

        public OperationMeasureContext MeasureContext { get; } = new OperationMeasureContext();

        /// <summary>Wear2/3 或预分配位点更新后通知 UI 刷新（FSM 后台线程触发）。</summary>
        public event EventHandler MeasureAllocationChanged;

        /// <summary>砂轮累计磨损达到配方上限（FSM 写盘后触发，仅提醒不拦链）。</summary>
        public event EventHandler<WheelWearLimitExceededEventArgs> WheelWearLimitExceeded;

        /// <summary>FailChain 停链时通知 UI 弹窗（FSM 后台线程触发）。</summary>
        public event EventHandler<OperationFsmFailEventArgs> FsmChainFailed;

        /// <summary>FSM 在 Wear/预分配写入 MeasureContext 后调用。</summary>
        internal void NotifyMeasureAllocationChanged()
        {
            MeasureAllocationChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>砂轮累计磨损 ≥ MaxLimit 时通知 UI 弹窗。</summary>
        internal void NotifyWheelWearLimitExceeded(double accumulated, double maxLimit)
        {
            WheelWearLimitExceeded?.Invoke(this, new WheelWearLimitExceededEventArgs(accumulated, maxLimit));
        }

        /// <summary>FailChain 后通知 UI：主态/子态/详情。</summary>
        internal void NotifyFsmChainFailed(string mainState, string subState, string message)
        {
            FsmChainFailed?.Invoke(this, new OperationFsmFailEventArgs(mainState, subState, message));
        }

        public OperationDevice(
            IControlCard controlCard,
            ICylinderManager cylinderManager,
            IInventerService inventerService,
            IProbeService probeService,
            ISystemConfigManager systemConfigManager,
            IRecipeService recipeService,
            IPlcService plcService)
        {
            ControlCard = controlCard;
            CylinderManager = cylinderManager;
            InventerService = inventerService;
            ProbeService = probeService;
            SystemConfigManager = systemConfigManager;
            RecipeService = recipeService;
            PlcService = plcService;

            Motion = new OperationSyncMotion(controlCard, systemConfigManager);
            CylinderSync = new OperationSyncCylinder(cylinderManager);
            ProbeSync = new OperationSyncProbe(probeService);
            InverterSync = new OperationSyncInverter(inventerService);
            VacuumSync = new OperationSyncVacuum(controlCard, cylinderManager);
            PlcHandler = new OperationSyncPlcHandler(plcService, controlCard);

            AttachFsm(new OperationFsm(this));
        }

        /// <summary>从系统配置与当前配方刷新运行参数（不改写 StopAfterLoading）。</summary>
        public void RefreshPrmFromConfig()
        {
            Prm.IsHandwareDemoPlatForm = SystemConfigManager.SoftwareConfig.IsHandwareDemoPlatForm;
            Prm.Recipe = RecipeService.UsingRecipe?.Parameters;
            Prm.StopAfter1stMeasure = SystemConfigManager.SoftwareConfig.StopAfter1stMeasure;
            Prm.StopAfterSafety = SystemConfigManager.SoftwareConfig.StopAfterSafety;
            Prm.StopAfterEscape = SystemConfigManager.SoftwareConfig.StopAfterEscape;
            Prm.SkipVacuumProbeMeasure = SystemConfigManager.SoftwareConfig.SkipVacuumProbeMeasure;
            Prm.UseRecipeThicknessForProcess = SystemConfigManager.SoftwareConfig.UseRecipeThicknessForProcess;
            Prm.BypassMeasureDressGates = SystemConfigManager.SoftwareConfig.BypassMeasureDressGates;
            Prm.BypassGrindPassGate = SystemConfigManager.SoftwareConfig.BypassGrindPassGate;
            Prm.SkipProcessWaterAndInnerDoor = SystemConfigManager.SoftwareConfig.SkipProcessWaterAndInnerDoor;
        }

        /// <summary>整链自动：清除 Loading 停链标志后启动 FSM（试跑停链标志仍取自配置）。</summary>
        public override bool StartAuto()
        {
            RefreshPrmFromConfig();
            Prm.StopAfterLoading = false;
            Prm.DressOnlyTrial = false;
            Prm.DressOnlyTrialChain23 = false;
            if (Prm.SkipVacuumProbeMeasure)
            {
                Logs.LogInfo(
                    "[OperationDevice] 已开启「跳过真空/探针/实测」：建破真空跳过、假探针采样、测厚用配方假数据。");
            }
            else if (Prm.UseRecipeThicknessForProcess)
            {
                Logs.LogInfo(
                    "[OperationDevice] 已开启「测厚用配方厚度」：建破真空与探头真实动作，预分配/Wear 用 OriginThick 及公式厚度。");
            }
            else if (Prm.BypassMeasureDressGates)
            {
                Logs.LogInfo(
                    "[OperationDevice] 已开启「屏蔽测厚/修刀门禁」：位点/探针片厚门禁屏蔽，工艺厚度用配方 OriginThick；建破真空仍执行。");
            }

            if (Prm.SkipProcessWaterAndInnerDoor)
            {
                Logs.LogInfo(
                    "[OperationDevice] 已开启「跳过加工水路与内门」：加工水阀不开、内门全程不动（可与门禁开关同开）。");
            }

            if (Prm.BypassGrindPassGate && !Prm.IsHandwareDemoPlatForm)
            {
                Logs.LogInfo(
                    "[OperationDevice] 已开启「屏蔽磨削及格」：Wear2/3/4 按 0 记账，不 TouchZ 补偿、不写砂轮累计、不重磨停链；探针/真空/水路仍真实。");
            }

            return base.StartAuto();
        }

        /// <summary>Loading 独立试跑：跑完 Loading 后停链，不进入 Measure/Process。</summary>
        public bool StartLoadingOnly()
        {
            RefreshPrmFromConfig();
            Prm.StopAfterLoading = true;
            Prm.StopAfter1stMeasure = false;
            Prm.StopAfterSafety = false;
            Prm.StopAfterEscape = false;
            Prm.DressOnlyTrial = false;
            Prm.DressOnlyTrialChain23 = false;
            return base.StartAuto();
        }

        /// <summary>Dress 独立试跑：从 2nd/3rdDress 准备步启动，完成后停链（跳过开阀等水）。</summary>
        /// <param name="stage">2=2ndDress，3=3rdDress。</param>
        /// <param name="chainTo3rd">true 且 stage=2 时，2nd 完成后自动接 3rdDress。</param>
        public bool StartDressOnly(int stage = 2, bool chainTo3rd = false)
        {
            if (!(Fsm is OperationFsm opFsm))
                return false;

            RefreshPrmFromConfig();
            Prm.DressOnlyTrial = true;
            Prm.DressOnlyStage = stage == 3 ? 3 : 2;
            Prm.DressOnlyTrialChain23 = chainTo3rd && Prm.DressOnlyStage == 2;
            Prm.StopAfterLoading = false;
            Prm.StopAfter1stMeasure = false;
            Prm.StopAfterSafety = false;
            Prm.StopAfterEscape = false;

            Fsm.IsPause = true;
            opFsm.ArmDressOnlyTrial(Prm.DressOnlyStage);
            Fsm.IsPause = false;
            return true;
        }
    }
}
