using Application.Workflow.Interfaces;
using Application.Workflow.Services;
using Core.Models;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Workflow
{
    [Module(ModuleName = Names.WorkflowModule, OnDemand = false)]
    public class WorkflowModule : IModule
    {
        public void OnInitialized(IContainerProvider containerProvider)
        {
            
        }

        public void RegisterTypes(IContainerRegistry containerRegistry)
        {

            containerRegistry.RegisterSingleton<IWorkflowService, WorkflowService>();
            containerRegistry.RegisterSingleton<GlobalModeController>();
            containerRegistry.RegisterSingleton<ChainManager>();
            containerRegistry.RegisterSingleton<IChainFactory, ChainFactory>();

        }
    }
}
