using Application.Share.Run.Chain;
using Application.Share.Run.GlobalMode;
using Logger;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;

namespace Application.Workflow
{
    public class ChainManager
    {
        private readonly List<StepChain> _chains = new List<StepChain>();
        private readonly GlobalModeController _globalMode;
        private readonly object _lock = new object();

        public ChainManager(GlobalModeController globalMode)
        {
            _globalMode = globalMode;
            // 监听全局模式变化
            _globalMode.WhenAnyValue(x => x.CurrentMode).Subscribe(mode =>
            {
                lock (_lock)
                {
                    if (mode == GlobalMode.Idle)
                    {
                        // 重置所有链条（内部会停止并清理状态）
                        foreach (var chain in _chains)
                        {
                            chain.Reset();
                        }
                    }
                }
            });
        }

        public void AddChain(StepChain chain)
        {
            lock (_lock) _chains.Add(chain);
        }

        public void RemoveChain(StepChain chain)
        {
            lock (_lock) _chains.Remove(chain);
        }

        public void StartAll()
        {
            List<StepChain> snapshot;
            lock (_lock)
            {
                snapshot = _chains.ToList();
            }

            if (_globalMode.CurrentMode != GlobalMode.Auto)
                throw new InvalidOperationException("Cannot start chains when not in Auto mode");

            foreach (var chain in snapshot)
            {
                if (chain.State == ChainState.Idle)
                {
                    // 异步启动，捕获异常并记录日志，不影响其他链条
                    _ = chain.StartAsync().ContinueWith(t =>
                    {
                        if (t.IsFaulted)
                            Logs.LogError($"启动链条失败: {t.Exception?.Message}");
                    }, TaskContinuationOptions.OnlyOnFaulted);
                }
            }
        }

        public void StopAll()
        {
            List<StepChain> snapshot;
            lock (_lock)
            {
                snapshot = _chains.ToList();
            }

            foreach (var chain in snapshot)
            {
                chain.Stop();
            }
        }

        public void SingleStep()
        {
            List<StepChain> snapshot;
            lock (_lock)
            {
                snapshot = _chains.ToList();
            }

            if (_globalMode.CurrentMode != GlobalMode.Manual)
                throw new InvalidOperationException("Single step only allowed in Manual mode");

            foreach (var chain in snapshot)
            {
                if (chain.State == ChainState.Idle)
                {
                    // 异步单步执行，捕获异常
                    _ = chain.SingleStepAsync().ContinueWith(t =>
                    {
                        if (t.IsFaulted)
                            Logs.LogError($"单步执行链条失败: {t.Exception?.Message}");
                    }, TaskContinuationOptions.OnlyOnFaulted);
                }
            }
        }
    }
}