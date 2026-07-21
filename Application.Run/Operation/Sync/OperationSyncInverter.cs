using Hardware.Inventer.Base;
using Logger;
using System;
using System.Threading;

namespace Application.Run.Operation.Sync
{
    /// <summary>主轴变频器同步：发令后轮询频率到达与停转完成。</summary>
    public class OperationSyncInverter
    {
        private const int PollDelayMs = 50;
        private const int DefaultFrequencyTimeoutMs = 30000;
        private const int DefaultStopTimeoutMs = 30000;

        private readonly IInventerService _inventer;

        private enum Phase
        {
            Idle,
            WaitingFrequency,
            WaitingStop
        }

        private Phase _phase = Phase.Idle;
        private DateTime _startedUtc;
        private int _timeoutMs;
        private double _targetRpm;

        public OperationSyncInverter(IInventerService inventer)
        {
            _inventer = inventer;
        }

        public void Reset()
        {
            _phase = Phase.Idle;
            _timeoutMs = 0;
            _targetRpm = 0;
        }

        /// <summary>设定转速并正转，等待频率到达；命令失败返回 false。</summary>
        public bool BeginRunForward(double rpm, int frequencyTimeoutMs = DefaultFrequencyTimeoutMs)
        {
            _targetRpm = rpm;
            _timeoutMs = frequencyTimeoutMs > 0 ? frequencyTimeoutMs : DefaultFrequencyTimeoutMs;

            var setOk = _inventer.SetRPMAsync(rpm).GetAwaiter().GetResult();
            if (!setOk)
            {
                Logs.LogError($"[SyncInverter] SetRPM 失败: {rpm} rpm");
                Reset();
                return false;
            }

            var runOk = _inventer.RunForwardAsync().GetAwaiter().GetResult();
            if (!runOk)
            {
                Logs.LogError($"[SyncInverter] RunForward 失败: {rpm} rpm");
                Reset();
                return false;
            }

            _phase = Phase.WaitingFrequency;
            _startedUtc = DateTime.UtcNow;
            Logs.LogInfo($"[SyncInverter] 主轴正转已发令: {rpm} rpm，等待频率到达");
            return true;
        }

        /// <summary>仅设定转速；可选是否等待频率到达。</summary>
        public bool BeginSetRpm(double rpm, bool waitFrequency = false, int frequencyTimeoutMs = DefaultFrequencyTimeoutMs)
        {
            _targetRpm = rpm;
            var setOk = _inventer.SetRPMAsync(rpm).GetAwaiter().GetResult();
            if (!setOk)
            {
                Logs.LogError($"[SyncInverter] SetRPM 失败: {rpm} rpm");
                Reset();
                return false;
            }

            if (!waitFrequency)
            {
                Reset();
                return true;
            }

            _timeoutMs = frequencyTimeoutMs > 0 ? frequencyTimeoutMs : DefaultFrequencyTimeoutMs;
            _phase = Phase.WaitingFrequency;
            _startedUtc = DateTime.UtcNow;
            return true;
        }

        /// <summary>轮询频率是否到达；超时通过 timedOut 返回，未完成返回 false。</summary>
        public bool PollFrequencyReached(out bool timedOut)
        {
            timedOut = false;
            if (_phase != Phase.WaitingFrequency)
                return false;

            if (_inventer.FrequencyReached)
            {
                Logs.LogInfo($"[SyncInverter] 频率到达，目标转速: {_targetRpm} rpm");
                Reset();
                return true;
            }

            if ((DateTime.UtcNow - _startedUtc).TotalMilliseconds > _timeoutMs)
            {
                Logs.LogError($"[SyncInverter] 等待频率到达超时 ({_timeoutMs}ms)，目标: {_targetRpm} rpm");
                timedOut = true;
                Reset();
                return false;
            }

            Thread.Sleep(PollDelayMs);
            return false;
        }

        /// <summary>自由停车；可选等待完全停转后再返回。</summary>
        public bool BeginFreeStop(bool waitStopped = true, int stopTimeoutMs = DefaultStopTimeoutMs)
        {
            var ok = _inventer.FreeStopAsync(waitStopped).GetAwaiter().GetResult();
            if (!ok)
            {
                Logs.LogError("[SyncInverter] FreeStop 失败");
                Reset();
                return false;
            }

            if (!waitStopped || !_inventer.IsRunning)
            {
                Reset();
                return true;
            }

            _timeoutMs = stopTimeoutMs > 0 ? stopTimeoutMs : DefaultStopTimeoutMs;
            _phase = Phase.WaitingStop;
            _startedUtc = DateTime.UtcNow;
            return true;
        }

        /// <summary>轮询主轴是否已停转；超时通过 timedOut 返回。</summary>
        public bool PollStopped(out bool timedOut)
        {
            timedOut = false;
            if (_phase != Phase.WaitingStop)
                return true;

            if (!_inventer.IsRunning)
            {
                Reset();
                return true;
            }

            if ((DateTime.UtcNow - _startedUtc).TotalMilliseconds > _timeoutMs)
            {
                Logs.LogError($"[SyncInverter] 等待停转超时 ({_timeoutMs}ms)");
                timedOut = true;
                Reset();
                return false;
            }

            Thread.Sleep(PollDelayMs);
            return false;
        }

        public bool FrequencyReached => _inventer.FrequencyReached;
        public bool IsRunning => _inventer.IsRunning;
        public double OutputTorque => _inventer.OutputTorque;
    }
}
