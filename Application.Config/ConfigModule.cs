using Application.Config.Services;
using Application.Config.ViewModels;
using Application.Config.Views;
using Application.Share.Config;
using Core.Models;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Config
{
    [Module(ModuleName = Names.ConfigModule, OnDemand = true)]
    public class ConfigModule : IModule
    {
        void IModule.OnInitialized(IContainerProvider containerProvider)
        {
            
        }

        void IModule.RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterSingleton<ISystemConfigManager, SystemConfigManager>();
            containerRegistry.RegisterForNavigation<ConfigView>();
            containerRegistry.RegisterForNavigation<ConfigAxisView>();
            containerRegistry.RegisterForNavigation<ConfigUserView>();
            containerRegistry.RegisterForNavigation<ConfigSoftwareView>();
            containerRegistry.RegisterForNavigation<ConfigOperationView>();
            containerRegistry.RegisterForNavigation<ConfigLoadView>();
            containerRegistry.RegisterForNavigation<ConfigToolView>();
            containerRegistry.RegisterForNavigation<ConfigOMMView>();
            containerRegistry.RegisterForNavigation<ConfigMPGView>();
        }
    }
}
