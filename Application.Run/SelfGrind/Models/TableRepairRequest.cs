namespace Application.Run.SelfGrind.Models
{
    public class TableRepairRequest
    {
        public double A { get; set; }

        public double B { get; set; }

        public double GrindAmount { get; set; }

        public SelfGrindConfig Config { get; set; }

        public SelfGrindPhaseWeights PhaseWeights { get; set; }

        /// <summary>Normal：连续运行；StepByStep：每阶段完成后自动暂停（调试界面）。</summary>
        public TableRepairRunMode RunMode { get; set; } = TableRepairRunMode.Normal;
    }
}