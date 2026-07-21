using HRT.Bcl.StateMachine.Special;
using Logger;
using System;
using Tensun.DeviceControl.Enums;

namespace Tensun.DeviceControl.Base
{
    /// <summary>Operation 设备基类：BCL RunForever + IsPause 驱动二维顺序状态机。</summary>
    public abstract class OperationDeviceBase<TParam> where TParam : class, new()
    {
        private readonly object _stateLock = new object();
        private DeviceState _state = DeviceState.Idle;
        private OperationMode _mode = OperationMode.Manual;

        /// <summary>当前挂接的 BCL StringSeqEventStateMachine2D。</summary>
        public StringSeqEventStateMachine2D Fsm
        {
            get;
            private set;
        }

        public TParam Prm { get; } = new TParam();

        protected OperationDeviceBase()
        {
        }

        /// <summary>挂接状态机：订阅通知后 Pause 并启动 RunForever。</summary>
        public void AttachFsm(StringSeqEventStateMachine2D fsm)
        {
            Fsm = fsm;
            fsm.OnStateChanged += (_, e) =>
            {
                var oldState = $"{e.PreviousMainState}.{e.PreviousState}";
                var newState = $"{e.CurrentMainState}.{e.CurrentState}";
                Logs.LogInfo($"状态切换：{oldState} -> {newState}");
            };

            fsm.OnFsmNotify += (_, e) =>
            {
                Logs.LogWarning($"FsmNotify {e}");
            };

            fsm.IsPause = true;
            fsm.RunForeverAsync();
        }

        /// <summary>启动自动：先 Pause+Reset 回首步，再解除 Pause（避免与 Forever tick 竞态）。</summary>
        public virtual bool StartAuto()
        {
            if (Fsm == null)
                return false;

            Fsm.IsPause = true;
            Fsm.Reset();
            Fsm.IsPause = false;
            return true;
        }

        /// <summary>停止自动：仅 Pause，硬收由 Abort 负责。</summary>
        public bool StopAuto(bool wait = false)
        {
            if (Fsm != null)
                Fsm.IsPause = true;
            return true;
        }

        /// <summary>暂停主链：BCL IsPause=true，保留 CurrentMainState/CurrentState 与相位标志。</summary>
        public void PauseAuto()
        {
            if (Fsm != null)
                Fsm.IsPause = true;
        }

        /// <summary>继续主链：仅 IsPause=false，不 Reset。</summary>
        public void ResumeAuto()
        {
            if (Fsm != null)
                Fsm.IsPause = false;
        }

        /// <summary>主链是否处于 BCL 暂停。</summary>
        public bool IsFsmPaused => Fsm?.IsPause == true;
    }
}
