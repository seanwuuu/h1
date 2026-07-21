using Hardware.Cylinder.Services;
using Hardware.Cylinder.Enum;
using System.Threading;

namespace Application.Run.Operation.Sync
{
    /// <summary>气缸双感应同步：Extend/Retract 发令后 tick 轮询到位。</summary>
    public class OperationSyncCylinder
    {
        private const int PollDelayMs = 50;
        private const int DefaultTimeoutMs = 30000;

        private readonly ICylinderManager _cylinderManager;
        private CylinderType? _pending;
        private bool _extend;
        private bool _commandSent;
        private System.DateTime _startedUtc;

        public OperationSyncCylinder(ICylinderManager cylinderManager)
        {
            _cylinderManager = cylinderManager;
        }

        public void Reset()
        {
            _pending = null;
            _commandSent = false;
        }

        public bool BeginExtend(CylinderType type)
        {
            _cylinderManager.GetCylinder(type).ExtendAsync(default).GetAwaiter().GetResult();
            _pending = type;
            _extend = true;
            _commandSent = true;
            _startedUtc = System.DateTime.UtcNow;
            return true;
        }

        public bool BeginRetract(CylinderType type)
        {
            _cylinderManager.GetCylinder(type).RetractAsync(default).GetAwaiter().GetResult();
            _pending = type;
            _extend = false;
            _commandSent = true;
            _startedUtc = System.DateTime.UtcNow;
            return true;
        }

        /// <summary>轮询气缸到位；超时 timedOut=true。</summary>
        public bool PollComplete(out bool timedOut, int timeoutMs = DefaultTimeoutMs)
        {
            timedOut = false;
            if (!_pending.HasValue || !_commandSent)
                return false;

            if ((System.DateTime.UtcNow - _startedUtc).TotalMilliseconds > timeoutMs)
            {
                Reset();
                timedOut = true;
                return false;
            }

            var cyl = _cylinderManager.GetCylinder(_pending.Value);
            var ok = _extend ? cyl.Status.IsExtended : cyl.Status.IsRetracted;
            if (ok)
            {
                Reset();
                return true;
            }

            Thread.Sleep(PollDelayMs);
            return false;
        }

        /// <summary>轮询气缸到位（忽略超时标志）。</summary>
        public bool PollComplete(int timeoutMs = DefaultTimeoutMs)
            => PollComplete(out _, timeoutMs);
    }
}
