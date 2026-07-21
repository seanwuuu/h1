using System;

namespace Application.Run.Operation.Device
{
    /// <summary>砂轮累计磨损达到配方上限时的事件参数。</summary>
    public sealed class WheelWearLimitExceededEventArgs : EventArgs
    {
        public double Accumulated { get; }
        public double MaxLimit { get; }

        public WheelWearLimitExceededEventArgs(double accumulated, double maxLimit)
        {
            Accumulated = accumulated;
            MaxLimit = maxLimit;
        }
    }
}
