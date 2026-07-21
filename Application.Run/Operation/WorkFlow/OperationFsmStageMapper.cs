using Application.Share.Config;
using System;

namespace Application.Run.Operation.WorkFlow
{
    /// <summary>将 FSM 主态.子态映射到预分配 StagePlan 标签，供进度箭头与下一目标位显示。</summary>
    public static class OperationFsmStageMapper
    {
        /// <summary>砂轮等待位（Loading/UnLoading，非 StagePlan）。</summary>
        public const string WheelWaitLabel = "__WheelWait__";

        /// <summary>SparkOut 后 Wheel→OMMPos（非 StagePlan）。</summary>
        public const string WheelOmmPosLabel = "__WheelOmmPos__";

        /// <summary>无对应 Wheel 阶段时返回 null（测高/SparkOut 停转等）。</summary>
        public static string MapToStageLabel(string fullState)
        {
            if (string.IsNullOrEmpty(fullState))
                return null;

            var dot = fullState.IndexOf('.');
            if (dot < 0)
                return null;

            return MapToStageLabel(fullState.Substring(0, dot), fullState.Substring(dot + 1));
        }

        /// <summary>由 FSM 主态与子态解析当前/下一 Wheel 目标阶段标签。</summary>
        public static string MapToStageLabel(string mainState, string subState)
        {
            if (string.IsNullOrEmpty(mainState))
                return null;

            switch (mainState)
            {
                case "Loading":
                case "UnLoading":
                    return subState == "Wheel等待位" ? WheelWaitLabel : null;

                case "Origin":
                    return "1st Rapid";

                case "Rapid":
                    return "1st Rapid";

                case "Safety":
                    return "1st Safety";

                case "1stGrind":
                    if (subState == "Wheel进给FirstZ"
                        || subState == "恢复加工冷却"
                        || subState == "改速")
                        return "1st Grind";
                    return null;

                case "1stSparkOut":
                    return MapSparkOutStageLabel(subState);

                case "2ndSparkOut":
                    return MapSparkOutStageLabel(subState);

                case "3rdSparkOut":
                    return MapSparkOutStageLabel(subState);

                case "2ndGrind":
                    return MapGrindApproachStageLabel(subState, "2nd Rapid", "2nd Safety", "2nd Grind");

                case "3rdGrind":
                    return MapGrindApproachStageLabel(subState, "3rd Rapid", "3rd Safety", "3rd Grind");

                default:
                    return null;
            }
        }

        private static string MapSparkOutStageLabel(string subState)
        {
            if (subState == "Escape退刀" || subState == "计时")
                return "Escape";
            if (subState == "Wheel到OMMPos")
                return WheelOmmPosLabel;
            return null;
        }

        private static string MapGrindApproachStageLabel(
            string subState, string rapidLabel, string safetyLabel, string grindLabel)
        {
            if (subState == "Rapid" || subState == "恢复加工冷却" || subState == "改速")
                return rapidLabel;
            if (subState == "Safety")
                return safetyLabel;
            if (subState == "进给")
                return grindLabel;
            return null;
        }

        /// <summary>StagePlan / 特殊标签 → 界面中文名。</summary>
        public static string FormatStageDisplayName(string stageLabel)
        {
            if (string.IsNullOrEmpty(stageLabel))
                return "—";

            switch (stageLabel)
            {
                case WheelWaitLabel:
                    return "砂轮等待位";
                case WheelOmmPosLabel:
                    return "砂轮 OMM 位";
                case "1st Rapid":
                    return "一磨快移位";
                case "1st Safety":
                    return "一磨安全位";
                case "1st Grind":
                    return "一磨进给位";
                case "2nd Rapid":
                    return "二磨快移位";
                case "2nd Safety":
                    return "二磨安全位";
                case "2nd Grind":
                case "2nd Grind (preview)":
                    return "二磨进给位";
                case "3rd Rapid":
                    return "三磨快移位";
                case "3rd Safety":
                    return "三磨安全位";
                case "3rd Grind":
                case "3rd Grind (preview)":
                    return "三磨进给位";
                case "Escape":
                    return "退刀位";
                default:
                    return stageLabel;
            }
        }

        /// <summary>解析 Wheel 目标 Z（μm）；预分配未完成时仅支持等待位/OMM 位。</summary>
        public static bool TryResolveWheelTargetZ(
            OperationMeasureContext ctx,
            WheelAxisParams wheelParams,
            string stageLabel,
            out double targetZUm)
        {
            targetZUm = 0;
            if (string.IsNullOrEmpty(stageLabel))
                return false;

            if (stageLabel == WheelWaitLabel)
            {
                targetZUm = wheelParams?.等待位 ?? 0;
                return targetZUm > 0;
            }

            if (stageLabel == WheelOmmPosLabel)
            {
                targetZUm = wheelParams?.OMMPos ?? 0;
                return targetZUm > 0;
            }

            if (ctx == null || !ctx.PreallocationDone)
                return false;

            foreach (var plan in ctx.StagePlans)
            {
                if (RowMatchesStage(plan.Label, stageLabel))
                {
                    targetZUm = plan.TargetZUm;
                    return targetZUm > 0;
                }
            }

            return false;
        }

        /// <summary>预分配行标签是否与 FSM 映射阶段一致（含 Grind preview 别名）。</summary>
        public static bool RowMatchesStage(string rowLabel, string mappedStageLabel)
        {
            if (string.IsNullOrEmpty(mappedStageLabel))
                return false;

            if (rowLabel == mappedStageLabel)
                return true;

            return NormalizeGrindLabel(rowLabel) == NormalizeGrindLabel(mappedStageLabel);
        }

        private static string NormalizeGrindLabel(string label)
        {
            switch (label)
            {
                case "2nd Grind (preview)":
                case "2nd Grind":
                    return "2nd Grind";
                case "3rd Grind (preview)":
                case "3rd Grind":
                    return "3rd Grind";
                default:
                    return label;
            }
        }
    }
}
