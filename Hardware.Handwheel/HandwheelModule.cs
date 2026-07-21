using Hardware.Handwheel.Services;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Handwheel
{
    public class HandwheelModule : IModule
    {
        public void OnInitialized(IContainerProvider containerProvider)
        {
            
        }

        public void RegisterTypes(IContainerRegistry containerRegistry)
        {
     
            containerRegistry.RegisterSingleton<IHandwheelService, HandwheelService>();
        }
    }
}
