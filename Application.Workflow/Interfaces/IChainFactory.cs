using Application.Share.Run.StepAbstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Workflow.Interfaces
{
    public interface IChainFactory
    {
        /// <summary>
        /// 创建一个空的步进链
        /// </summary>
        StepChain CreateChain();

        /// <summary>
        /// 创建一个包含初始步骤的步进链
        /// </summary>
        StepChain CreateChain(params (string name, Func<CancellationToken, Task<StepResult>> action)[] steps);
    }
}
