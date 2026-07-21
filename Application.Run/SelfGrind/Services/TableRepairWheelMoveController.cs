using Hardware.ControlCard.Base;

using Logger;

using System;

using System.Threading;

using System.Threading.Tasks;



namespace Application.Run.SelfGrind.Services

{

    internal class TableRepairWheelMoveController

    {

        public const double PositionToleranceUm = 1.0;



        public const double RapidPhaseToleranceUm = 10.0;



        public const double SafetyPhaseToleranceUm = 5.0;



        /// <summary>回零到位容差（μm）。与定位段 1μm 分离，覆盖回零后 ~-1.5μm 稳态。</summary>

        public const double HomePositionToleranceUm = 10.0;



        private const int MoveLoopDelayMs = 100;

        private const int StallTickThreshold = 30;

        private const double StallPositionDeltaUm = 0.5;

        private const int MaxHomeMoveAttempts = 2;

        private const int HomeLogThrottleMs = 500;

        private const double HomeLogPositionDeltaUm = 5.0;



        private readonly IControlCard _controlCard;

        private Task<bool> _activeMoveTask;

        private DateTime _lastHomeLogUtc = DateTime.MinValue;

        private double _lastHomeLoggedPos = double.NaN;



        public TableRepairWheelMoveController(IControlCard controlCard)

        {

            _controlCard = controlCard;

        }



        public void Reset()

        {

            _activeMoveTask = null;

            _lastHomeLogUtc = DateTime.MinValue;

            _lastHomeLoggedPos = double.NaN;

        }



        public bool IsAtTarget(double targetUm)

        {

            return IsAtTarget(targetUm, PositionToleranceUm, double.NaN, false);

        }



        public bool IsAtTarget(

            double targetUm,

            double toleranceUm,

            double segmentStartUm,

            bool allowDirectionalOvershoot)

        {

            var current = GetWheelPosition();

            return IsAtTargetPosition(current, targetUm, toleranceUm, segmentStartUm, allowDirectionalOvershoot);

        }



        public bool IsAtHomeTarget(double targetUm)

        {

            var current = GetWheelPosition();

            return Math.Abs(current - targetUm) <= HomePositionToleranceUm;

        }



        public double GetWheelPosition()

        {

            return _controlCard.GetActualPosition((ushort)AxisType.Wheel);

        }



        public async Task<bool> TickMoveUntilAsync(

            double targetUm,

            double speedUmS,

            Func<Task> awaitRunGateAsync,

            Action throwIfTorqueAccident,

            Func<Task> onEachTickAsync,

            CancellationToken cancellationToken,

            double positionToleranceUm = PositionToleranceUm,

            double segmentStartUm = double.NaN,

            bool allowDirectionalOvershoot = false,

            bool enableStallDetection = false,

            Func<bool> shouldAbortEarly = null)

        {

            Reset();



            var stallTicks = 0;

            var stallReferencePos = double.NaN;



            while (!IsAtTarget(targetUm, positionToleranceUm, segmentStartUm, allowDirectionalOvershoot))

            {

                if (shouldAbortEarly != null && shouldAbortEarly())

                {

                    Reset();

                    return true;

                }



                await awaitRunGateAsync().ConfigureAwait(false);

                throwIfTorqueAccident();



                if (shouldAbortEarly != null && shouldAbortEarly())

                {

                    Reset();

                    return true;

                }



                if (onEachTickAsync != null)

                {

                    await onEachTickAsync().ConfigureAwait(false);

                }



                if (_activeMoveTask != null && _activeMoveTask.IsCompleted)

                {

                    var moveOk = await AwaitAndClearActiveMoveAsync().ConfigureAwait(false);

                    if (enableStallDetection && moveOk)

                    {

                        if (TryAdvanceStallDetection(

                                GetWheelPosition(),

                                ref stallReferencePos,

                                ref stallTicks)

                            && stallTicks >= StallTickThreshold)

                        {

                            var pos = GetWheelPosition();

                            Logs.LogError(

                                $"[SelfGrind-Move] position stall target={targetUm:F3} pos={pos:F3} " +

                                $"tolerance={positionToleranceUm:F3} stallTicks={stallTicks}");

                            Reset();

                            return false;

                        }

                    }

                    else if (moveOk)

                    {

                        stallTicks = 0;

                        stallReferencePos = double.NaN;

                    }

                }

                //启动任务代码块

                if (_activeMoveTask == null || _activeMoveTask.IsCompleted)

                {

                    _activeMoveTask = null;

                    _controlCard.SetSpeed(AxisType.Wheel, speedUmS);

                    _activeMoveTask = _controlCard.MoveAbsoluteAsync(

                        AxisType.Wheel,

                        targetUm,

                        cancellationToken);

                }



                await Task.Delay(MoveLoopDelayMs, cancellationToken).ConfigureAwait(false);

            }



            if (_activeMoveTask != null && !_activeMoveTask.IsCompleted)

            {

                await AwaitAndClearActiveMoveAsync().ConfigureAwait(false);

            }

            else

            {

                Reset();

            }



            return true;

        }



        private static bool IsAtTargetPosition(

            double current,

            double targetUm,

            double toleranceUm,

            double segmentStartUm,

            bool allowDirectionalOvershoot)

        {

            if (Math.Abs(current - targetUm) <= toleranceUm)

            {

                return true;

            }



            if (!allowDirectionalOvershoot || double.IsNaN(segmentStartUm))

            {

                return false;

            }



            if (segmentStartUm < targetUm)

            {

                return current >= targetUm - toleranceUm;

            }



            if (segmentStartUm > targetUm)

            {

                return current <= targetUm + toleranceUm;

            }



            return false;

        }



        private static bool TryAdvanceStallDetection(

            double currentPos,

            ref double stallReferencePos,

            ref int stallTicks)

        {

            if (double.IsNaN(stallReferencePos))

            {

                stallReferencePos = currentPos;

                stallTicks = 0;

                return false;

            }



            if (Math.Abs(currentPos - stallReferencePos) < StallPositionDeltaUm)

            {

                stallTicks++;

            }

            else

            {

                stallReferencePos = currentPos;

                stallTicks = 0;

            }



            return stallTicks >= StallTickThreshold;

        }



        /// <summary>过载强制回零：绝对移动到 encoder 0，使用回零容差判定到位。</summary>

        public async Task<bool> TickReturnToZeroUntilAsync(

            double speedUmS,

            Func<Task> awaitRunGateAsync,

            Action throwIfTorqueAccident,

            Func<Task> onEachTickAsync,

            CancellationToken cancellationToken,

            Func<bool> shouldAbortEarly = null)

        {

            const double targetUm = 0;

            var loopStarted = DateTime.UtcNow;

            Reset();



            var encoderPos = GetWheelPosition();

            Logs.LogInfo(

                $"[SelfGrind-Overload-Home] enter encoderPos={encoderPos:F3} target=0 speed={speedUmS:F0}um/s tolerance={HomePositionToleranceUm:F3}");



            if (IsAtHomeTarget(targetUm))

            {

                Logs.LogInfo(

                    $"[SelfGrind-Overload-Home] already at target encoderPos={encoderPos:F3}; skip MoveAbsoluteAsync");

                LogOverloadHomeExit(encoderPos, loopStarted, true);

                return true;

            }



            while (!IsAtHomeTarget(targetUm))

            {

                if (shouldAbortEarly != null && shouldAbortEarly())

                {

                    Reset();

                    encoderPos = GetWheelPosition();

                    Logs.LogInfo(

                        $"[SelfGrind-Overload-Home] aborted early encoderPos={encoderPos:F3}");

                    return IsAtHomeTarget(targetUm);

                }



                await awaitRunGateAsync().ConfigureAwait(false);

                throwIfTorqueAccident();



                if (shouldAbortEarly != null && shouldAbortEarly())

                {

                    Reset();

                    encoderPos = GetWheelPosition();

                    Logs.LogInfo(

                        $"[SelfGrind-Overload-Home] aborted early encoderPos={encoderPos:F3}");

                    return IsAtHomeTarget(targetUm);

                }



                if (onEachTickAsync != null)

                {

                    await onEachTickAsync().ConfigureAwait(false);

                }



                if (_activeMoveTask != null && _activeMoveTask.IsCompleted)

                {

                    var moveOk = await AwaitAndClearActiveMoveAsync().ConfigureAwait(false);

                    if (!moveOk)

                    {

                        encoderPos = GetWheelPosition();

                        Logs.LogWarning(

                            $"[SelfGrind-Overload-Home] MoveAbsoluteAsync(0) failed encoderPos={encoderPos:F3}");

                    }

                }



                if (_activeMoveTask == null || _activeMoveTask.IsCompleted)

                {

                    _activeMoveTask = null;

                    encoderPos = GetWheelPosition();

                    Logs.LogInfo(

                        $"[SelfGrind-Overload-Home] issuing MoveAbsoluteAsync(0) encoderPos={encoderPos:F3} speed={speedUmS:F0}um/s");

                    _controlCard.SetSpeed(AxisType.Wheel, speedUmS);

                    _activeMoveTask = _controlCard.MoveAbsoluteAsync(

                        AxisType.Wheel,

                        targetUm,

                        cancellationToken);

                }



                encoderPos = GetWheelPosition();

                LogOverloadHomeTickThrottled(encoderPos, IsAtHomeTarget(targetUm));

                await Task.Delay(MoveLoopDelayMs, cancellationToken).ConfigureAwait(false);

            }



            encoderPos = GetWheelPosition();

            var homeOk = IsAtHomeTarget(targetUm);

            LogOverloadHomeExit(encoderPos, loopStarted, homeOk);

            Reset();

            return homeOk;

        }



        private async Task<bool> AwaitAndClearActiveMoveAsync()

        {

            var task = _activeMoveTask;

            _activeMoveTask = null;



            if (task == null)

            {

                return false;

            }



            try

            {

                return await task.ConfigureAwait(false);

            }

            catch (Exception ex)

            {

                Logs.LogWarning($"[SelfGrind-Move] MoveAbsoluteAsync faulted: {ex.Message}");

                return false;

            }

        }



        private void LogOverloadHomeExit(double encoderPos, DateTime loopStarted, bool homeOk)

        {

            Logs.LogInfo(

                $"[SelfGrind-Overload-Home] exit ok={homeOk} encoderPos={encoderPos:F3} elapsedMs={(DateTime.UtcNow - loopStarted).TotalMilliseconds:F0}");

        }



        private void LogOverloadHomeTickThrottled(double encoderPos, bool isAtHomeTarget)

        {

            var now = DateTime.UtcNow;

            var deltaFromLast = double.IsNaN(_lastHomeLoggedPos)

                ? double.MaxValue

                : Math.Abs(encoderPos - _lastHomeLoggedPos);

            var throttleElapsed = (now - _lastHomeLogUtc).TotalMilliseconds;



            if (throttleElapsed < HomeLogThrottleMs && deltaFromLast < HomeLogPositionDeltaUm)

            {

                return;

            }



            _lastHomeLogUtc = now;

            _lastHomeLoggedPos = encoderPos;

            Logs.LogInfo(

                $"[SelfGrind-Overload-Home] tick encoderPos={encoderPos:F3} isAtHomeTarget={isAtHomeTarget}");

        }



        public async Task<bool> TickHomeUntilAsync(

            Func<Task> awaitRunGateAsync,

            Action throwIfTorqueAccident,

            Func<Task> onEachTickAsync,

            CancellationToken cancellationToken)

        {

            var loopStarted = DateTime.UtcNow;

            Reset();



            var encoderPos = GetWheelPosition();

            Logs.LogInfo(

                $"[SelfGrind-Home] TickHomeUntilAsync enter encoderPos={encoderPos:F3} target=0 homeTolerance={HomePositionToleranceUm:F3}");



            await awaitRunGateAsync().ConfigureAwait(false);

            throwIfTorqueAccident();

            if (onEachTickAsync != null)

            {

                await onEachTickAsync().ConfigureAwait(false);

            }



            if (IsAtHomeTarget(0))

            {

                Logs.LogInfo(

                    $"[SelfGrind-Home] already at home encoderPos={encoderPos:F3}; skip MoveToZeroAsync");

                LogHomeExit(encoderPos, loopStarted);

                return true;

            }



            for (var attempt = 1; attempt <= MaxHomeMoveAttempts; attempt++)

            {

                await awaitRunGateAsync().ConfigureAwait(false);

                throwIfTorqueAccident();

                if (onEachTickAsync != null)

                {

                    await onEachTickAsync().ConfigureAwait(false);

                }



                encoderPos = GetWheelPosition();

                Logs.LogInfo(

                    $"[SelfGrind-Home] issuing MoveToZeroAsync attempt={attempt}/{MaxHomeMoveAttempts} encoderPos={encoderPos:F3}");



                _activeMoveTask = _controlCard.MoveToZeroAsync(AxisType.Wheel, cancellationToken);

                var encoderBeforeAwait = encoderPos;



                while (_activeMoveTask != null && !_activeMoveTask.IsCompleted)

                {

                    cancellationToken.ThrowIfCancellationRequested();

                    await awaitRunGateAsync().ConfigureAwait(false);

                    throwIfTorqueAccident();



                    if (onEachTickAsync != null)

                    {

                        await onEachTickAsync().ConfigureAwait(false);

                    }



                    encoderPos = GetWheelPosition();

                    LogHomeTickThrottled(encoderPos, IsAtHomeTarget(0), "running", false);

                    await Task.Delay(MoveLoopDelayMs, cancellationToken).ConfigureAwait(false);

                }



                var homeOk = await AwaitAndLogMoveToZeroResultAsync(encoderBeforeAwait).ConfigureAwait(false);

                encoderPos = GetWheelPosition();



                if (homeOk && IsAtHomeTarget(0))

                {

                    LogHomeExit(encoderPos, loopStarted);

                    return true;

                }



                if (homeOk)

                {

                    Logs.LogWarning(

                        $"[SelfGrind-Home] MoveToZeroAsync ok but encoderPos={encoderPos:F3} outside homeTolerance={HomePositionToleranceUm:F3}");

                }

                else if (attempt < MaxHomeMoveAttempts)

                {

                    Logs.LogWarning($"[SelfGrind-Home] MoveToZeroAsync failed on attempt {attempt}; retrying.");

                }

            }



            encoderPos = GetWheelPosition();

            Logs.LogError(

                $"[SelfGrind-Home] TickHomeUntilAsync failed after {MaxHomeMoveAttempts} attempts finalPos={encoderPos:F3}");

            Reset();

            return false;

        }



        private void LogHomeExit(double encoderPos, DateTime loopStarted)

        {

            Logs.LogInfo(

                $"[SelfGrind-Home] TickHomeUntilAsync exit encoderPos={encoderPos:F3} elapsedMs={(DateTime.UtcNow - loopStarted).TotalMilliseconds:F0}");

            Reset();

        }



        private async Task<bool> AwaitAndLogMoveToZeroResultAsync(double encoderPosBeforeAwait)

        {

            var task = _activeMoveTask;

            _activeMoveTask = null;



            if (task == null)

            {

                return false;

            }



            var homeOk = false;

            try

            {

                homeOk = await task.ConfigureAwait(false);

            }

            catch (Exception ex)

            {

                Logs.LogWarning($"[SelfGrind-Home] MoveToZeroAsync faulted: {ex.Message}");

            }



            var encoderAfter = GetWheelPosition();

            Logs.LogInfo(

                $"[SelfGrind-Home] MoveToZeroAsync finished ok={homeOk} encoderBefore={encoderPosBeforeAwait:F3} encoderAfter={encoderAfter:F3}");



            return homeOk;

        }



        private void LogHomeTickThrottled(

            double encoderPos,

            bool isAtHomeTarget,

            string moveTaskState,

            bool issuingMoveToZero)

        {

            var now = DateTime.UtcNow;

            var deltaFromLast = double.IsNaN(_lastHomeLoggedPos)

                ? double.MaxValue

                : Math.Abs(encoderPos - _lastHomeLoggedPos);

            var throttleElapsed = (now - _lastHomeLogUtc).TotalMilliseconds;



            if (!issuingMoveToZero

                && throttleElapsed < HomeLogThrottleMs

                && deltaFromLast < HomeLogPositionDeltaUm)

            {

                return;

            }



            _lastHomeLogUtc = now;

            _lastHomeLoggedPos = encoderPos;

            Logs.LogInfo(

                $"[SelfGrind-Home] tick encoderPos={encoderPos:F3} target=0 isAtHomeTarget={isAtHomeTarget} moveTask={moveTaskState} issuingMoveToZero={issuingMoveToZero}");

        }

    }

}