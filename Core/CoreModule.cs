using Core.Config;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core
{
    public class CoreModule : IModule
    {
        void IModule.OnInitialized(IContainerProvider containerProvider)
        {
     
        }

        void IModule.RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterSingleton<IConfigManager, ConfigManager>();
        }
    }
}
