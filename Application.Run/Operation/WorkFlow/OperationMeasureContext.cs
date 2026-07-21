using System;
using System.Collections.Generic;

namespace Application.Run.Operation.WorkFlow
{
    /// <summary>预分配时冻结的单步 Wheel 计划（目标 Z + 配方速度与下发速度）。</summary>
    public sealed class OperationStagePlan
    {
        /// <summary>阶段标签，如 1st Rapid、2nd Grind (preview)。</summary>
        public string Label { get; set; } = string.Empty;

        /// <summary>Wheel 目标 Z（μm）。</summary>
        public double TargetZUm { get; set; }

        /// <summary>配方速度原值。</summary>
        public double RecipeSpeed { get; set; }

        /// <summary>FSM 实际下发速度（μm/s，与 RecipeSpeed 一致）。</summary>
        public double SetSpeed { get; set; }

        /// <summary>速度换算说明（保留字段；FSM 不再使用 ×250）。</summary>
        public string SpeedNote { get; set; } = string.Empty;

        /// <summary>本段 Wheel 起点 Z（μm）。</summary>
        public double StartZUm { get; set; }

        /// <summary>本段 |TargetZ − StartZ|（μm）。</summary>
        public double DeltaZUm { get; set; }

        /// <summary>移动预估用时（秒）= DeltaZUm / SetSpeed。</summary>
        public double EstimatedSeconds { get; set; }

        /// <summary>弹窗位点/速度列文案（不含预估）。</summary>
        public string DetailLine =>
            string.IsNullOrEmpty(SpeedNote)
                ? $"{Label}  Z={TargetZUm:F2} μm  速度={RecipeSpeed:F1}（下发={SetSpeed:F1}）  ΔZ={DeltaZUm:F0} μm"
                : $"{Label}  Z={TargetZUm:F2} μm  配方={RecipeSpeed:F1} → 下发={SetSpeed:F0} {SpeedNote}  ΔZ={DeltaZUm:F0} μm";

        /// <summary>弹窗预估用时列文案。</summary>
        public string EstimateText =>
            EstimatedSeconds > 0 ? $"预估≈{EstimatedSeconds:F1}s" : "预估—";

        /// <summary>弹窗单行展示文案（兼容旧绑定）。</summary>
        public string DisplayLine => $"{DetailLine}  {EstimateText}";

        /// <summary>按新起终点重算 ΔZ 与预估用时（Wear 后 patch StagePlans）。</summary>
        public void SetMovement(double startZUm, double targetZUm)
        {
            StartZUm = startZUm;
            TargetZUm = targetZUm;
            DeltaZUm = Math.Abs(targetZUm - startZUm);
            EstimatedSeconds = SetSpeed > 0 ? DeltaZUm / SetSpeed : 0;
        }
    }

    /// <summary>测高轮次上下文：采样数据与测高1后预分配位点（内存入库，不驱动砂轮）。</summary>
    public class OperationMeasureContext
    {
        /// <summary>当前测高轮次 1~4。</summary>
        public int Round { get; set; } = 1;

        /// <summary>当前角度索引 0~5。</summary>
        public int AngleIndex { get; set; }

        /// <summary>本轮片厚采样（每角最多 3 个：CH0/1/2−CH3）。</summary>
        public List<double> BatchData { get; } = new List<double>();

        /// <summary>本轮关阀后归档的片厚。</summary>
        public List<double> AllAnglesData { get; } = new List<double>();

        /// <summary>本轮各角 CH3（台厚）采样。</summary>
        public List<double> TableThickSamples { get; } = new List<double>();

        /// <summary>本轮测厚结果（Round1 为 18 点 Max，其它为均值取整）。</summary>
        public double LastMeasureThick { get; set; }

        /// <summary>有效片厚点数（期望测高1为 18）。</summary>
        public int ThickSampleCount { get; set; }

        /// <summary>测高1 片厚 T0（μm）= max(18)。</summary>
        public double T0 { get; set; }

        /// <summary>目标厚度（μm）= T0 − 配方总磨量；测高1 预分配后整链冻结。</summary>
        public double TargetThick { get; set; }

        /// <summary>台厚 TableThick（μm），来自 CH3 有效均值；不进 SafetyZ。</summary>
        public double TableThick { get; set; }

        /// <summary>触台 Z 快照（μm）= 预分配时 Config Z_AxisTableTouchPosition。</summary>
        public double TouchZ { get; set; }

        /// <summary>1st 预留去除量（预分配算出）。</summary>
        public double A1 { get; set; }

        /// <summary>2nd 预留去除量（配方 SecondWorkWear）。</summary>
        public double A2 { get; set; }

        /// <summary>3rd 预留去除量（配方 ThirdWorkWear）。</summary>
        public double A3 { get; set; }

        /// <summary>1st Rapid 目标 Z（μm）= SafetyZ − RapidSafetyGap。</summary>
        public double RapidZ { get; set; }

        /// <summary>1st Safety 目标 Z（μm）= TouchZ − T0（厚度面，非 Gap 模型）。</summary>
        public double SafetyZ { get; set; }

        /// <summary>1st Grind 目标 Z（μm）。</summary>
        public double FirstZ { get; set; }

        /// <summary>2nd Grind 目标 Z（μm）；R1 预推 FirstZ+A2，Wear 闭环前为 preview。</summary>
        public double SecondZ { get; set; }

        /// <summary>3rd Grind 目标 Z（μm）；R1 预推 SecondZ+A3，Wear 闭环前为 preview。</summary>
        public double ThirdZ { get; set; }

        /// <summary>Escape 目标 Z（μm）= ThirdZ − EscapeCutDis。</summary>
        public double EscapeZ { get; set; }

        /// <summary>2nd Rapid（Gap 模型）= SafetyZ2 − RapidSafetyGap。</summary>
        public double RapidZ2 { get; set; }

        /// <summary>2nd Safety（Gap 模型）= SecondZ − SecondSafetyGap。</summary>
        public double SafetyZ2 { get; set; }

        /// <summary>3rd Rapid（Gap 模型）= SafetyZ3 − RapidSafetyGap。</summary>
        public double RapidZ3 { get; set; }

        /// <summary>3rd Safety（Gap 模型）= ThirdZ − ThirdSafetyGap。</summary>
        public double SafetyZ3 { get; set; }

        /// <summary>测高2 片厚 T2（μm）。</summary>
        public double T2 { get; set; }

        /// <summary>测高3 片厚 T3（μm）。</summary>
        public double T3 { get; set; }

        /// <summary>1st 段 Wear 补偿量（μm）。</summary>
        public double Wear2 { get; set; }

        /// <summary>2nd 段 Wear 补偿量（μm，M1 仅厚度差）。</summary>
        public double Wear3 { get; set; }

        /// <summary>Wear 修订代次：0=R1 预分配 preview，1=Wear2 后，2=Wear3 后。</summary>
        public int WearRevision { get; set; }

        /// <summary>预分配是否已成功写入。</summary>
        public bool PreallocationDone { get; set; }

        /// <summary>各阶段 Wheel 目标位与速度快照（测高1预分配时一次性写入）。</summary>
        public List<OperationStagePlan> StagePlans { get; } = new List<OperationStagePlan>();

        public static readonly string[] AngleLabels =
        {
            "壹号正角度", "壹号负角度", "贰号正角度", "贰号负角度", "叁号正角度", "叁号负角度"
        };

        /// <summary>按轮次清空采样；不清除已完成的预分配位点。</summary>
        public void ResetForRound(int round)
        {
            Round = round;
            AngleIndex = 0;
            BatchData.Clear();
            AllAnglesData.Clear();
            TableThickSamples.Clear();
            LastMeasureThick = 0;
            ThickSampleCount = 0;
        }

        /// <summary>清空预分配与测厚记账（整链初始化时调用）。</summary>
        public void ResetAllocation()
        {
            T0 = TargetThick = TableThick = TouchZ = A1 = A2 = A3 = 0;
            RapidZ = SafetyZ = FirstZ = SecondZ = ThirdZ = EscapeZ = 0;
            RapidZ2 = SafetyZ2 = RapidZ3 = SafetyZ3 = 0;
            T2 = T3 = Wear2 = Wear3 = 0;
            WearRevision = 0;
            StagePlans.Clear();
            PreallocationDone = false;
            LastMeasureThick = 0;
            ThickSampleCount = 0;
            TableThickSamples.Clear();
        }
    }
}
