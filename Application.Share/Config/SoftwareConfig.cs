using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Share.Config
{
    public class SoftwareConfig
    {
        public string Title { get; set; } = "基板减薄运动控制系统";
        public double WindowWidth { get; set; } = 1800;
        public double WindowHeight { get; set; } = 1000;

        public double AxisMoveStepMM { get; set; } = 1000;

        public double Z_AxisTableTouchPosition { get; set; } = 80826;

        public double DressWheelPosition { get; set; } = 15161;

        public double DressTouchPosition { get; set; } = 19730;

        /// <summary>false = 生产模式（真实 IO/探针/水路联锁）；true = 演示台架模式</summary>
        public bool IsHandwareDemoPlatForm { get; set; } = false;

        /// <summary>
        /// true = Operation 主流程走 FSM（OperationDevice）；false = 沿用 CarChain。
        /// 与 LoadingOnlyTrial / StopAfter1stMeasure / StopAfterSafety / StopAfterEscape 组合试跑。默认 false。
        /// </summary>
        public bool UseOperationFsm { get; set; } = false;

        /// <summary>
        /// 仅当 UseOperationFsm=true 时生效：true = Loading 完成后停链（不进 Measure/Process）。
        /// 优先级高于后续试跑开关。默认 false。
        /// </summary>
        public bool LoadingOnlyTrial { get; set; } = false;

        /// <summary>
        /// 仅当 UseOperationFsm=true 且 LoadingOnlyTrial=false 时生效：
        /// true = 1stMeasure（含预分配入库）完成后停链，不进 Origin。默认 false。
        /// </summary>
        public bool StopAfter1stMeasure { get; set; } = false;

        /// <summary>
        /// 仅当 UseOperationFsm=true 且前两个试跑开关均为 false 时生效：
        /// true = 跑到 Safety 后经 UnLoading 停链，不进 Grind。默认 false。
        /// </summary>
        public bool StopAfterSafety { get; set; } = false;

        /// <summary>
        /// 仅当 UseOperationFsm=true 且 Loading/1stMeasure/Safety 试跑均为 false 时生效：
        /// true = 跑完 Escape（含 1st~3rd Grind/SparkOut）后经 UnLoading 停链，不进 4thMeasure。默认 false。
        /// </summary>
        public bool StopAfterEscape { get; set; } = false;

        /// <summary>
        /// 跳过真空/探针/实测（非台架时空跑）。台架开时真空/探针仍可由台架跳过。默认 false。
        /// </summary>
        public bool SkipVacuumProbeMeasure { get; set; } = false;

        /// <summary>
        /// 测厚工艺用配方 OriginThick/公式厚度，真空与探头仍真实动作；与 SkipVacuumProbeMeasure 互斥（后者优先全跳过）。默认 false。
        /// </summary>
        public bool UseRecipeThicknessForProcess { get; set; } = false;

        /// <summary>联调：屏蔽测厚/修刀位点与探针片厚门禁；真空仍正常建破；与 SkipVacuumProbeMeasure 勿同开。默认 false。</summary>
        public bool BypassMeasureDressGates { get; set; } = false;

        /// <summary>联调：空跑不磨片时屏蔽 Wear2/3/4 磨削及格；Wear/dT 按 0 不计 TouchZ 与砂轮累计；探针/真空/水路仍真实。生产须关。默认 false。</summary>
        public bool BypassGrindPassGate { get; set; } = false;

        /// <summary>已废弃：旧「跳过真空并屏蔽门禁」键；加载时并入 BypassMeasureDressGates 后清零。</summary>
        public bool SkipVacuumBypassPositionGates { get; set; } = false;

        /// <summary>联调：跳过加工水路/内门（内门全程不动）；与门禁/真空开关独立。默认 false。</summary>
        public bool SkipProcessWaterAndInnerDoor { get; set; } = false;

        /// <summary>已废弃：旧「整链演示」键；加载时并入 SkipVacuumProbeMeasure 后清零。</summary>
        public bool EnableOperationDemoShow { get; set; } = false;
    }
}
