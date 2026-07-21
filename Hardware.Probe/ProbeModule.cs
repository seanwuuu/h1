using Core.Models;
using Hardware.Probe.Services;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Probe
{

    [Module(ModuleName = Names.ProbeModule, OnDemand = true)]
  
    public class ProbeModule : IModule
    {
        public void OnInitialized(IContainerProvider containerProvider)
        {
            
           
        }

        public void RegisterTypes(IContainerRegistry containerRegistry)
        {
           
            containerRegistry.RegisterSingleton<IProbeService, ProbeService>();
        }
    }
}
