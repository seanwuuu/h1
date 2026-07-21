using Application.Share.Run.Chain;
using Application.Share.Run.GlobalMode;
using Application.Workflow.Interfaces;
using Logger;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Workflow.Services
{
    public class WorkflowService : ReactiveObject, IWorkflowService
    {
        public GlobalModeController GlobalModeController { get; }


        private readonly ChainManager _chainManager;
        private readonly Dictionary<StepChain, IDisposable> _completionSubscriptions;



        public WorkflowService(GlobalModeController globalMode, ChainManager chainManager)
        {
            GlobalModeController = globalMode ;
            _chainManager = chainManager;
            _completionSubscriptions = new Dictionary<StepChain, IDisposable>();
        }

        public void AddChain(StepChain chain)
        {
            _chainManager.AddChain(chain);
            var subscription = chain.StateObservable
                .Where(state => state == ChainState.Completed)
                .ObserveOn(RxApp.MainThreadScheduler)
                .Subscribe(async _ =>
                {
                    try
                    {
                        if (GlobalModeController.CurrentMode == GlobalMode.Auto && GlobalModeController.IsCyclic)
                        {
                            chain.Reset();
                            await chain.StartAsync();
                        }
                    }
                    catch (Exception ex)
                    {
                     
                        Logs.LogError($"链自动重启失败: {ex.Message}");
                      
                    }
                });
            _completionSubscriptions.Add(chain, subscription);
        }
        public void RemoveChain(StepChain chain) => _chainManager.RemoveChain(chain);
        public void StartAllChains() => _chainManager.StartAll();
        public void StopAllChains() => _chainManager.StopAll();
        public void SingleStepAllChains() => _chainManager.SingleStep();
    }
}
