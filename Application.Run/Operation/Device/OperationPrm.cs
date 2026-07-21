using Application.Recipe.Models;

namespace Application.Run.Operation.Device
{
    /// <summary>Operation 运行参数：配方与试跑/演示标志。</summary>
    public class OperationPrm
    {
        public RecipeParameter Recipe { get; set; } = new RecipeParameter();

        public bool IsHandwareDemoPlatForm { get; set; }

        public bool IsDryRun { get; set; }

        /// <summary>true = Loading 完成后停主链（独立试跑，不进入 Measure/Process）。</summary>
        public bool StopAfterLoading { get; set; }

        /// <summary>true = 1stMeasure 完成后停主链（不进入 Origin/Process）。</summary>
        public bool StopAfter1stMeasure { get; set; }

        /// <summary>true = Safety 到位后经 UnLoading 停链（不进入 Grind）。</summary>
        public bool StopAfterSafety { get; set; }

        /// <summary>true = Escape 完成后经 UnLoading 停链（不进入 4thMeasure）。</summary>
        public bool StopAfterEscape { get; set; }

        /// <summary>true = 只跑 Dress 段，完成后停链（不进 Grind）；跳过开阀等水。</summary>
        public bool DressOnlyTrial { get; set; }

        /// <summary>Dress 独立试跑段：2=2ndDress，3=3rdDress。</summary>
        public int DressOnlyStage { get; set; } = 2;

        /// <summary>true = 独立试跑 2nd 完成后自动衔接 3rd（一次按钮跑两段）。</summary>
        public bool DressOnlyTrialChain23 { get; set; }

        /// <summary>跳过真空/探针/实测（非台架空跑）；台架开时真空/探针仍可由台架跳过。</summary>
        public bool SkipVacuumProbeMeasure { get; set; }

        /// <summary>工艺厚度走配方（OriginThick/R2+ 公式）；真空/探头仍真实（不与 SkipVacuumProbeMeasure 同时用于工艺）。</summary>
        public bool UseRecipeThicknessForProcess { get; set; }

        /// <summary>联调：屏蔽测厚/修刀位点与探针片厚门禁；真空仍正常建破；与 SkipVacuumProbeMeasure 勿同开。</summary>
        public bool BypassMeasureDressGates { get; set; }

        /// <summary>联调：空跑不磨片时 Wear2/3/4 按 0 记账，跳过磨削及格判定与 TouchZ/砂轮写盘。</summary>
        public bool BypassGrindPassGate { get; set; }

        /// <summary>联调：跳过加工水路/内门（内门全程不动）；与门禁/真空开关独立。</summary>
        public bool SkipProcessWaterAndInnerDoor { get; set; }
    }
}
