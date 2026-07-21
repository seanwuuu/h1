namespace Application.Run.SelfGrind.Models
{
    public class TableRepairSessionCheckpoint
    {
        public TableRepairWorkflowStep Step { get; set; }

        public TableRepairRequest Request { get; set; }

        /// <summary>流程开始时 Wheel Z，距零点 um（C）。</summary>
        public double RecordedStartPosition { get; set; }

        /// <summary>安全阶段目标位 D = B − SafetyEndBuffer，距零点 um。</summary>
        public double SafetyPosition { get; set; }

        /// <summary>快进终点 C = D − RapidApproachOffset，距零点 um。</summary>
        public double RapidPosition { get; set; }

        /// <summary>切削终点（标定 B + 研磨量），距零点 um。</summary>
        public double GrindTargetPosition { get; set; }

        /// <summary>快进途中开冷却液位置 (起点 + C) / 2，距零点 um。</summary>
        public double CoolantReferencePosition { get; set; }

        /// <summary>Escape 绝对目标，阶段入口一次写入，距零点 um。</summary>
        public double EscapeTargetUm { get; set; }

        /// <summary>当前阶段位移进度起点，距零点 um。</summary>
        public double MoveSegmentStartUm { get; set; }

        /// <summary>安全阶段过载稳定化剩余秒数。</summary>
        public double SafetyStabilizeRemainingSeconds { get; set; }

        public double SparkOutElapsedSeconds { get; set; }

        public double CompletedWeightRatio { get; set; }

        public bool SpindleAndTableRunning { get; set; }

        public bool CoolantEnabled { get; set; }

        /// <summary>Rapid 中点动作（喷水+转轴）已成功完成。</summary>
        public bool RapidMidpointPassed { get; set; }
    }
}