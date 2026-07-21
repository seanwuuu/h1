using Application.Share.Run.Chain;
using Application.Share.Run.StepAbstractions;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using Stateless;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Workflow
{
    public class StepChain : ReactiveObject
    {
        private readonly List<StepBase> _steps = new List<StepBase>();
        private int _currentIndex = -1;
        private readonly StateMachine<ChainState, ChainTrigger> _chainSM;
        private CancellationTokenSource _cts;
        private Task _runTask;
        private readonly object _lock = new object();

        [Reactive]
        public ChainState State { get; private set; }

        public IObservable<ChainState> StateObservable => this.WhenAnyValue(x => x.State);
        public IReadOnlyList<StepBase> Steps => _steps;
        public int CurrentStepIndex => _currentIndex;
        public StepBase CurrentStep => (_currentIndex >= 0 && _currentIndex < _steps.Count) ? _steps[_currentIndex] : null;

        public event Action<StepBase> StepStarted;
        public event Action<StepBase, StepResult> StepFinished;

        public StepChain() : this(Enumerable.Empty<StepBase>()) { }

        public StepChain(IEnumerable<StepBase> steps)
        {
            _steps.AddRange(steps);
            State = ChainState.Idle;
            _chainSM = new StateMachine<ChainState, ChainTrigger>(ChainState.Idle);
            _chainSM.OnTransitioned(t => State = t.Destination);

            _chainSM.Configure(ChainState.Idle)
                .Permit(ChainTrigger.Start, ChainState.Running);

            _chainSM.Configure(ChainState.Running)
                .Permit(ChainTrigger.Stop, ChainState.Idle)
                .Permit(ChainTrigger.Complete, ChainState.Completed)
                .Permit(ChainTrigger.CriticalError, ChainState.Error);

            _chainSM.Configure(ChainState.Error)
                .Permit(ChainTrigger.Stop, ChainState.Idle);

            _chainSM.Configure(ChainState.Completed)
                .Permit(ChainTrigger.Stop, ChainState.Idle);
        }

        public StepChain AddStep(StepBase step)
        {
            lock (_lock) _steps.Add(step);
            return this;
        }

        public StepChain AddSteps(IEnumerable<StepBase> steps)
        {
            lock (_lock) _steps.AddRange(steps);
            return this;
        }

        public void ClearSteps()
        {
            lock (_lock) _steps.Clear();
        }

        public async Task StartAsync(CancellationToken externalToken = default)
        {
            Task oldTask = null;
            lock (_lock)
            {
                if (_chainSM.State != ChainState.Idle)
                    throw new InvalidOperationException($"Chain state is {_chainSM.State}, cannot start.");
                if (_steps.Count == 0)
                    throw new InvalidOperationException("No steps defined in the chain.");

                _chainSM.Fire(ChainTrigger.Start);
                _cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
                oldTask = _runTask;
                _runTask = RunInternalAsync(_cts.Token);
            }

            // 等待旧任务完成（如果有），确保新链条不会与旧任务并发执行
            if (oldTask != null && !oldTask.IsCompleted)
            {
                try { await oldTask.ConfigureAwait(false); }
                catch { /* 忽略已完成任务的异常 */ }
            }

            await _runTask;
        }

        private async Task RunInternalAsync(CancellationToken ct)
        {
            _currentIndex = 0;
            while (_currentIndex < _steps.Count && _chainSM.State == ChainState.Running)
            {
                var step = _steps[_currentIndex];
                StepStarted?.Invoke(step);
                var result = await step.RunAsync(ct);
                StepFinished?.Invoke(step, result);

                if (_chainSM.State != ChainState.Running)
                    break;

                if (result == StepResult.CriticalError)
                {
                    _chainSM.Fire(ChainTrigger.CriticalError);
                    break;
                }
                else if (result == StepResult.Failure)
                {
                    _chainSM.Fire(ChainTrigger.Stop);
                    break;
                }
                else if (result == StepResult.Success)
                {
                    _currentIndex++;
                }
            }

            if (_chainSM.State == ChainState.Running)
                _chainSM.Fire(ChainTrigger.Complete);
        }

        public void Stop()
        {
            lock (_lock)
            {
                if (_chainSM.CanFire(ChainTrigger.Stop))
                {
                    _chainSM.Fire(ChainTrigger.Stop);
                    _cts?.Cancel();
                }
            }
        }

        public async Task SingleStepAsync()
        {
            lock (_lock)
            {
                if (_chainSM.State != ChainState.Idle)
                    throw new InvalidOperationException($"Cannot single step when chain state is {_chainSM.State}");
                if (_currentIndex >= _steps.Count)
                    return;
                _chainSM.Fire(ChainTrigger.Start);
            }

            var step = _steps[_currentIndex];
            StepStarted?.Invoke(step);
            var result = await step.RunAsync(CancellationToken.None);
            StepFinished?.Invoke(step, result);

            if (result == StepResult.Success)
                _currentIndex++;
            else if (result == StepResult.Failure || result == StepResult.CriticalError)
                _chainSM.Fire(ChainTrigger.CriticalError);
        }

        /// <summary>
        /// 重置链条（同步方法）。等待旧后台任务完成（最多1秒超时），然后重置状态和步骤。
        /// </summary>
        public void Reset()
        {
            Task oldTask = null;
            lock (_lock)
            {
                if (_chainSM.State != ChainState.Idle)
                {
                    _chainSM.Fire(ChainTrigger.Stop);
                }
                oldTask = _runTask;
                _runTask = null;
            }

            // 等待旧任务完全结束（避免状态冲突）
            if (oldTask != null && !oldTask.IsCompleted)
            {
                try
                {
                    // 等待最多1秒，避免 UI 线程长时间阻塞。若超时，记录警告并继续。
                    if (!oldTask.Wait(1000))
                    {
                        Logs.LogWarning($"重置链条时等待旧任务完成超时（1秒），强制继续。");
                    }
                }
                catch (AggregateException ae)
                {
                    // 忽略任务取消或失败异常
                    foreach (var inner in ae.InnerExceptions)
                    {
                        if (!(inner is OperationCanceledException))
                            Logs.LogWarning($"重置链条时旧任务异常: {inner.Message}");
                    }
                }
            }

            lock (_lock)
            {
                _currentIndex = 0;
                foreach (var step in _steps) step.Reset();
                _cts?.Dispose();
                _cts = null;
                // _runTask 已置 null
            }
        }

        private enum ChainTrigger { Start, Stop, Complete, CriticalError }
    }
}