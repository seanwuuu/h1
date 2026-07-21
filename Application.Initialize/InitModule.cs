
using Application.Initialize.Services;
using Application.Initialize.ViewModels;
using Application.Initialize.Views;
using Application.Share.Init;
using Core.Models;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Initialize
{
    [Module(ModuleName = Names.InitModule, OnDemand = true)]
    [ModuleDependency(Names.ConfigModule)]
    [ModuleDependency(Names.ControlCardLeisaiModule)]
    [ModuleDependency(Names.CylinderModule)]
    [ModuleDependency(Names.ProbeModule)]

   

    public class InitModule : IModule
    {
        void IModule.OnInitialized(IContainerProvider containerProvider)
        {
           
        }

        void IModule.RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterForNavigation<InitView>();
            containerRegistry.RegisterSingleton<IHardwareManager, HardwareManager>();
        }
    }
}
