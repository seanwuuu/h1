namespace Application.Run.Services
{
    /// <summary>FSM 主态.子态 → 中文运行状态。</summary>
    public static class OperationFsmStateDisplayMapper
    {
        public static string Map(string mainState, string subState)
        {
            if (string.IsNullOrEmpty(mainState))
                return "空闲";

            switch (mainState)
            {
                case "Loading":
                    return "上料 · " + MapSub(subState, subState);
                case "1stMeasure":
                case "2ndMeasure":
                case "3rdMeasure":
                case "4thMeasure":
                    return MapMeasure(mainState) + " · " + MapSub(subState, subState);
                case "Origin":
                    return "原点 · " + MapSub(subState, subState);
                case "Rapid":
                    return "一磨快移 · " + MapSub(subState, subState);
                case "Safety":
                    return "一磨接近 · " + MapSub(subState, subState);
                case "1stGrind":
                    return "一磨 · " + MapGrindSub(subState);
                case "1stSparkOut":
                    return "一磨光整 · " + MapSub(subState, subState);
                case "2ndGrind":
                    return "二磨 · " + MapGrindSub(subState);
                case "2ndSparkOut":
                    return "二磨光整 · " + MapSub(subState, subState);
                case "2ndDress":
                    return "二磨修刀 · " + MapSub(subState, subState);
                case "3rdGrind":
                    return "三磨 · " + MapGrindSub(subState);
                case "3rdSparkOut":
                    return "三磨光整 · " + MapSub(subState, subState);
                case "3rdDress":
                    return "三磨修刀 · " + MapSub(subState, subState);
                case "UnLoading":
                    return "下料 · " + MapSub(subState, subState);
                case "结束":
                    return "结束 · " + MapSub(subState, "退出");
                default:
                    return string.IsNullOrEmpty(subState) ? mainState : $"{mainState} · {subState}";
            }
        }

        public static string MapFullState(string fullState)
        {
            if (string.IsNullOrEmpty(fullState))
                return "空闲";

            var dot = fullState.IndexOf('.');
            if (dot < 0)
                return Map(fullState, string.Empty);

            return Map(fullState.Substring(0, dot), fullState.Substring(dot + 1));
        }

        private static string MapMeasure(string mainState)
        {
            switch (mainState)
            {
                case "1stMeasure": return "测高1";
                case "2ndMeasure": return "测高2";
                case "3rdMeasure": return "测高3";
                case "4thMeasure": return "测高4";
                default: return mainState;
            }
        }

        private static string MapGrindSub(string subState)
        {
            if (subState == "Wheel进给FirstZ" || subState == "进给")
                return "进给";
            if (subState == "Rapid")
                return "快移";
            if (subState == "Safety")
                return "接近";
            if (subState == "改速" || subState == "恢复加工冷却")
                return subState;
            return MapSub(subState, subState);
        }

        private static string MapSub(string subState, string fallback)
        {
            return string.IsNullOrEmpty(subState) ? fallback : subState;
        }
    }
}
