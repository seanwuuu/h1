using Application.Share.Run.StepAbstractions;
using Application.Workflow.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Workflow.Services
{
    public class ChainFactory : IChainFactory
    {
        public StepChain CreateChain()
        {
            return new StepChain();
        }

        public StepChain CreateChain(params (string name, Func<CancellationToken, Task<StepResult>> action)[] steps)
        {
            var chain = new StepChain();
            foreach (var step in steps)
            {
                chain.AddStep(new DelegateStep(step.name, step.action));
            }
            return chain;
        }
    }
}
