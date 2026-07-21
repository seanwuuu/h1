using Core.Models;
using Hardware.ControlCard.Base;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.ControlCard.LeiSai
{
    [Module(ModuleName = Names.ControlCardLeisaiModule, OnDemand = true)]

    public class ControlCardLeisaiModuleL : IModule
    {
        public void OnInitialized(IContainerProvider containerProvider)
        {
          
        }

        public void RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterSingleton<IControlCard, ControlCardLeiSai>();
        }
    }
}
