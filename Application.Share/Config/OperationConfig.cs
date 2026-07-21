using System;

namespace Application.Share.Config
{
    public class OperationConfig
    {
        public bool AutoCompensationWithGrinding { get; set; }

        public bool AutoCompensationWithDressing { get; set; }

        public double WheelZAxisSafetyLimitUm { get; set; } = 90000;

        public int VacuumExhaustTimeMs { get; set; } = 2000;

        public int VacuumCloseTimeMs { get; set; } = 500;

        public int VacuumOffPioDelayTimeMs { get; set; } = 300;

        /// <summary>转台 Handler 上料位（与 Table 轴绝对位置同单位）</summary>
        public double HandlerLoadingPositionDeg { get; set; }

        /// <summary>转台 Handler 下料位（与 Table 轴绝对位置同单位）</summary>
        public double HandlerUnloadingPositionDeg { get; set; }
    }
}
