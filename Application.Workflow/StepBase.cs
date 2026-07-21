using Application.Share.Run.StepAbstractions;
using ReactiveUI.Fody.Helpers;
using Stateless;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Workflow
{
    public abstract class StepBase
    {
        private readonly StateMachine<StepState, StepTrigger> _machine;

    
        [Reactive]
        public StepState State { get; private set; }

        public string Name { get; }

        /// <summary>
        /// 获取或设置当此步骤执行失败时，应跳转到的目标步骤名称。
        /// 若为 null 或空字符串，则不跳转，链条将根据失败策略暂停或停止。
        /// </summary>
        public string FailureJumpToStepName { get; set; }

        protected StepBase(string name)
        {
            Name = name;
            State = StepState.Pending;
            _machine = new StateMachine<StepState, StepTrigger>(StepState.Pending);
            _machine.OnTransitioned(t => State = t.Destination);

            _machine.Configure(StepState.Pending)
                .Permit(StepTrigger.Start, StepState.Executing);

            _machine.Configure(StepState.Executing)
                .Permit(StepTrigger.Succeed, StepState.Completed)
                .Permit(StepTrigger.Fail, StepState.Failed);

            // 允许从 Completed 状态重置回 Pending
            _machine.Configure(StepState.Completed)
                .Permit(StepTrigger.Reset, StepState.Pending);

            _machine.Configure(StepState.Failed)
                .Permit(StepTrigger.Reset, StepState.Pending);
        }

        public async Task<StepResult> RunAsync(CancellationToken ct)
        {
            if (!_machine.CanFire(StepTrigger.Start))
                return StepResult.Failure;

            _machine.Fire(StepTrigger.Start); // 状态切换到 Executing
            try
            {
                var result = await ExecuteCoreAsync(ct);
                if (result == StepResult.Success)
                    _machine.Fire(StepTrigger.Succeed);
                else if (result == StepResult.Failure)
                    _machine.Fire(StepTrigger.Fail);
                else if (result == StepResult.CriticalError)
                {
                    _machine.Fire(StepTrigger.Fail);
                    return StepResult.CriticalError;
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                _machine.Fire(StepTrigger.Fail);
                return StepResult.Failure;
            }
            catch
            {
                _machine.Fire(StepTrigger.Fail);
                return StepResult.Failure;
            }
        }

        protected abstract Task<StepResult> ExecuteCoreAsync(CancellationToken ct);

        public  virtual  void Reset()
        {
            if (_machine.CanFire(StepTrigger.Reset))
                _machine.Fire(StepTrigger.Reset);
        }

        private enum StepTrigger { Start, Succeed, Fail, Reset }
    }
}
