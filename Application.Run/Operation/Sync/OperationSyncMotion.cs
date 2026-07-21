using Application.Share.Config;
using Hardware.ControlCard.Base;
using Logger;
using System;
using System.Threading;

namespace Application.Run.Operation.Sync
{
    /// <summary>轴运动同步：绝对定位轮询到位；连续运动无相位发令（不占用绝对定位会话）。</summary>
    public class OperationSyncMotion
    {
        private enum MovePhase
        {
            None,
            EnsuringReady,
            Moving
        }

        private const int PollDelayMs = 20;
        private const int EnsureReadyTimeoutMs = 15000;
        private const int DefaultMoveTimeoutMs = 120000;
        private const int DiagnosticLogIntervalMs = 30000;
        private const short OperationEnabledState = 4;
        private const short FaultStateMin = 6;
        private const short FaultStateMax = 7;

        private readonly IControlCard _controlCard;
        private readonly ISystemConfigManager _systemConfigManager;
        private MovePhase _phase = MovePhase.None;
        private AxisType? _pendingAxis;
        /// <summary>待到位逻辑目标（度或 μm），Poll 与 GetActualPosition 同单位比对。</summary>
        private double _pendingTarget;
        private double _pendingSpeed;
        private double _pollTolerance = 5.0;
        private bool _ensureReadyStarted;
        private DateTime _readyStartedUtc;
        private DateTime _moveStartedUtc;
        private long _lastDiagnosticLogMs;

        /// <summary>最近一次失败分类。</summary>
        public SyncMotionFailKind LastFailKind { get; private set; }

        /// <summary>最近一次失败说明（供 FSM FailChain 拼接）。</summary>
        public string LastFailDetail { get; private set; } = string.Empty;

        public OperationSyncMotion(IControlCard controlCard, ISystemConfigManager systemConfigManager)
        {
            _controlCard = controlCard ?? throw new ArgumentNullException(nameof(controlCard));
            _systemConfigManager = systemConfigManager ?? throw new ArgumentNullException(nameof(systemConfigManager));
        }

        /// <summary>清除进行中的移动会话（保留 LastFail* 供 FSM 读取）。</summary>
        public void Reset()
        {
            _phase = MovePhase.None;
            _pendingAxis = null;
            _ensureReadyStarted = false;
            _lastDiagnosticLogMs = 0;
        }

        /// <summary>建立移动会话；就绪与发令由 PollMoveComplete 分 tick 完成。</summary>
        public bool BeginMoveAbsolute(AxisType axis, double targetPos, double speed)
        {
            if (_phase != MovePhase.None)
                Reset();

            ClearFail();
            _pendingAxis = axis;
            _pendingTarget = targetPos;
            _pendingSpeed = speed;
            _ensureReadyStarted = false;
            _lastDiagnosticLogMs = 0;
            _phase = MovePhase.EnsuringReady;
            _readyStartedUtc = DateTime.UtcNow;
            return true;
        }

        /// <summary>
        /// 发令连续运动（不等到位、不占用绝对定位相位；供 Origin 转台）。
        /// </summary>
        public bool BeginMoveContinue(AxisType axis, double speed, MoveDirection direction)
        {
            ClearFail();
            if (!_controlCard.SetSpeed(axis, speed))
            {
                SetFail(SyncMotionFailKind.CommandFailed, $"{axis} 连续运动设速失败 speed={speed:F0}");
                Logs.LogError($"[SyncMotion] {LastFailDetail}");
                return false;
            }

            var ok = _controlCard.MoveContinueAsync(axis, direction).GetAwaiter().GetResult();
            if (!ok)
            {
                SetFail(SyncMotionFailKind.CommandFailed, $"{axis} 连续运动发令失败 direction={direction}");
                Logs.LogError($"[SyncMotion] {LastFailDetail}");
                return false;
            }

            Logs.LogInfo($"[SyncMotion] {axis} 连续运动已发令 speed={speed:F0} direction={direction}");
            return true;
        }

        /// <summary>轮询就绪、发令与到位；false 表示 Continue，timedOut=true 表示失败。</summary>
        public bool PollMoveComplete(out bool timedOut, double tolerance = 5.0, int timeoutMs = DefaultMoveTimeoutMs)
        {
            timedOut = false;
            if (_phase == MovePhase.None || !_pendingAxis.HasValue)
                return false;

            _pollTolerance = tolerance;
            var axis = _pendingAxis.Value;

            if (_phase == MovePhase.EnsuringReady)
                return PollEnsuringReady(axis, ref timedOut);

            return PollMoving(axis, ref timedOut, tolerance, timeoutMs);
        }

        /// <summary>轮询到位（不返回 timedOut）。</summary>
        public bool PollMoveComplete(double tolerance = 5.0, int timeoutMs = DefaultMoveTimeoutMs)
            => PollMoveComplete(out _, tolerance, timeoutMs);

        private bool PollEnsuringReady(AxisType axis, ref bool timedOut)
        {
            if ((DateTime.UtcNow - _readyStartedUtc).TotalMilliseconds > EnsureReadyTimeoutMs)
            {
                SetFail(SyncMotionFailKind.ReadyTimeout, $"{axis} 轴就绪超时（{EnsureReadyTimeoutMs}ms）");
                Logs.LogError($"[SyncMotion] {LastFailDetail}");
                Reset();
                timedOut = true;
                return false;
            }

            var state = _controlCard.GetMachinbeState(axis);
            if (IsDriveFault(state))
            {
                SetFail(SyncMotionFailKind.DriveFault, $"{axis} 驱动器故障，状态码: {state}");
                Logs.LogError($"[SyncMotion] {LastFailDetail}");
                Reset();
                timedOut = true;
                return false;
            }

            if (state != OperationEnabledState)
            {
                if (!_ensureReadyStarted)
                {
                    Logs.LogInfo($"[SyncMotion] {axis} 未就绪(状态={state})，自动复位+使能");
                    _controlCard.AxisResume(axis);
                    _controlCard.AxisEnable(axis, true);
                    _ensureReadyStarted = true;
                }

                Thread.Sleep(PollDelayMs);
                return false;
            }

            if (TryCompleteIfAlreadyAtTarget(axis, _pollTolerance))
                return true;

            if (!IssueMoveCommand(axis))
            {
                Reset();
                timedOut = true;
                return false;
            }

            _phase = MovePhase.Moving;
            _moveStartedUtc = DateTime.UtcNow;
            _lastDiagnosticLogMs = 0;
            Thread.Sleep(PollDelayMs);
            return false;
        }

        private bool PollMoving(AxisType axis, ref bool timedOut, double tolerance, int timeoutMs)
        {
            var elapsedMs = (DateTime.UtcNow - _moveStartedUtc).TotalMilliseconds;
            var state = _controlCard.GetMachinbeState(axis);
            var pos = _controlCard.GetActualPosition((ushort)axis);
            var moveDone = _controlCard.IsAxisMoveDone(axis);

            if (elapsedMs > timeoutMs)
            {
                SetFail(
                    SyncMotionFailKind.MoveTimeout,
                    $"{axis} 移动超时（{timeoutMs}ms）state={state} pos={pos:F2} target={_pendingTarget:F2}");
                Logs.LogError($"[SyncMotion] {LastFailDetail}");
                Reset();
                timedOut = true;
                return false;
            }

            if (IsDriveFault(state))
            {
                SetFail(SyncMotionFailKind.DriveFault, $"{axis} 移动中驱动器故障，状态码: {state}");
                Logs.LogError($"[SyncMotion] {LastFailDetail}");
                Reset();
                timedOut = true;
                return false;
            }

            if (elapsedMs - _lastDiagnosticLogMs >= DiagnosticLogIntervalMs)
            {
                _lastDiagnosticLogMs = (long)elapsedMs;
                Logs.LogInfo(
                    $"[SyncMotion] {axis} 等待到位: state={state} pos={pos:F2} target={_pendingTarget:F2} " +
                    $"moveDone={moveDone} tol={tolerance:F1} elapsed={elapsedMs / 1000:F0}s");
            }

            if (!moveDone)
            {
                Thread.Sleep(PollDelayMs);
                return false;
            }

            if (Math.Abs(pos - _pendingTarget) > tolerance)
            {
                Thread.Sleep(PollDelayMs);
                return false;
            }

            Logs.LogInfo(
                $"[SyncMotion] {axis} 到位: pos={pos:F2} target={_pendingTarget:F2} elapsed={elapsedMs / 1000:F1}s");
            ClearFail();
            Reset();
            return true;
        }

        /// <summary>已在容差内且运动完成时跳过发令。</summary>
        private bool TryCompleteIfAlreadyAtTarget(AxisType axis, double tolerance)
        {
            if (!_controlCard.IsAxisMoveDone(axis))
                return false;

            var pos = _controlCard.GetActualPosition((ushort)axis);
            if (Math.Abs(pos - _pendingTarget) > tolerance)
                return false;

            Logs.LogInfo($"[SyncMotion] {axis} 已在目标位 pos={pos:F2} target={_pendingTarget:F2}，跳过移动");
            ClearFail();
            Reset();
            return true;
        }

        /// <summary>就绪后下发速度；Type=2 将逻辑度 ×10 后调 MoveAbsolute，_pendingTarget 仍为逻辑度供 Poll 比对。</summary>
        private bool IssueMoveCommand(AxisType axis)
        {
            if (!_controlCard.SetSpeed(axis, _pendingSpeed))
            {
                SetFail(SyncMotionFailKind.CommandFailed, $"{axis} 设置速度失败 speed={_pendingSpeed:F0}");
                Logs.LogError($"[SyncMotion] {LastFailDetail}");
                return false;
            }

            var type = _systemConfigManager.ControlCardConfig.ControlCardParameter[axis]?.Type ?? 0;
            var cardDistance = ToCardAbsoluteDistance(_pendingTarget, type);

            if (!_controlCard.MoveAbsolute(axis, cardDistance))
            {
                SetFail(
                    SyncMotionFailKind.CommandFailed,
                    $"{axis} 移动命令失败 logical={_pendingTarget:F2} cardUnit={cardDistance:F2}");
                Logs.LogError($"[SyncMotion] {LastFailDetail}");
                return false;
            }

            Logs.LogInfo(
                $"[SyncMotion] {axis} 就绪，下发移动 logical={_pendingTarget:F2} cardUnit={cardDistance:F2} speed={_pendingSpeed:F0} type={type}");
            return true;
        }

        private void SetFail(SyncMotionFailKind kind, string detail)
        {
            LastFailKind = kind;
            LastFailDetail = detail;
        }

        private void ClearFail()
        {
            LastFailKind = SyncMotionFailKind.None;
            LastFailDetail = string.Empty;
        }

        private static double ToCardAbsoluteDistance(double logicalTarget, int axisType)
            => axisType == 2 ? logicalTarget * 10.0 : logicalTarget;

        private static bool IsDriveFault(short state)
            => state >= FaultStateMin && state <= FaultStateMax;
    }
}
