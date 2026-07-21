using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Workflow.Interfaces
{
    public interface IWorkflowService
    {
        /// <summary>
        /// 全局模式控制器（可直接绑定 CurrentMode）
        /// </summary>
        GlobalModeController GlobalModeController { get; }

        /// <summary>
        /// 添加一个步进链到全局管理器
        /// </summary>
        void AddChain(StepChain chain);

        /// <summary>
        /// 从全局管理器移除步进链
        /// </summary>
        void RemoveChain(StepChain chain);

        /// <summary>
        /// 启动所有空闲链（必须在 Auto 模式下）
        /// </summary>
        void StartAllChains();

        /// <summary>
        /// 停止所有链
        /// </summary>
        void StopAllChains();

        /// <summary>
        /// 手动模式下单步执行所有链
        /// </summary>
        void SingleStepAllChains();
    }
}
