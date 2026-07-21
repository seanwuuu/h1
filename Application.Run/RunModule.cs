using Application.Run.Operation.Device;
using Application.Run.SelfGrind.Services;
using Application.Run.SelfGrind.ViewModels;
using Application.Run.SelfGrind.Views;
using Application.Run.Services;
using Application.Run.ViewModels;
using Application.Run.Views;
using Application.Share.Run;
using Application.Workflow;
using Application.Workflow.Interfaces;
using Application.Workflow.Services;
using Core.Models;
using Logger;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Run
{
    [Module(ModuleName = Names.RunModule, OnDemand = true)]
    [ModuleDependency(Names.WorkflowModule)]
    public class RunModule : IModule
    {
        void IModule.OnInitialized(IContainerProvider containerProvider)
        {
            var operationViewModel = containerProvider.Resolve<OperationViewModel>();

            
            Logs.LogInfo("OperationViewModel 已强制加载并完成订阅");
        }

        void IModule.RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterForNavigation<RunView>();
            containerRegistry.RegisterForNavigation<OperationView>();
            containerRegistry.RegisterSingleton<OperationDevice>();
            containerRegistry.RegisterSingleton<OperationViewModel>();
            containerRegistry.RegisterForNavigation<ManualView>();
            containerRegistry.RegisterForNavigation<DressView>();
            containerRegistry.RegisterForNavigation<RecipeView>();
           
            containerRegistry.RegisterForNavigation<RecipeAutoDressView>();
            containerRegistry.RegisterForNavigation<RecipeMeasureView>();
            containerRegistry.RegisterForNavigation<RecipeSafety1stView>();
          
            containerRegistry.RegisterForNavigation<OMMView>();
            containerRegistry.RegisterForNavigation<CIMView>();
            containerRegistry.RegisterForNavigation<LogView>();

            containerRegistry.RegisterSingleton<IVirtualKeyboardService, VirtualKeyboardService>();

       

            containerRegistry.RegisterDialog<WarmUpDialogView, WarmUpDialogViewModel>();
            containerRegistry.RegisterDialog<FsmPreallocationDialogView, FsmPreallocationDialogViewModel>();
            containerRegistry.RegisterDialog<OperationFsmRunView, OperationFsmRunViewModel>();
            containerRegistry.RegisterDialog<RecipeSelectDialogView, RecipeSelectDialogViewModel>();
            containerRegistry.RegisterDialog<SelfGrindView, SelfGrindViewModel>();
            containerRegistry.RegisterDialog<SelfGrindDebugView, SelfGrindDebugViewModel>();
            containerRegistry.RegisterSingleton<ISelfGrindConfigService, SelfGrindConfigService>();
            containerRegistry.RegisterSingleton<ISelfGrindMessagesService, SelfGrindMessagesService>();
            containerRegistry.RegisterSingleton<ISelfGrindLimitsService, SelfGrindLimitsService>();
            containerRegistry.RegisterSingleton<ITableRepairWorkflow, TableRepairWorkflow>();


            containerRegistry.RegisterSingleton<ISelfDressConfigService, SelfDressConfigService>();
            containerRegistry.RegisterDialog<SelfDressDialogView, SelfDressDialogViewModel>();
            containerRegistry.RegisterDialog<HoldProgressDialogView, HoldProgressDialogViewModel>();





        }
    }
}
