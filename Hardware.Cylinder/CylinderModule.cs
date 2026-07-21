using Core.Models;
using Hardware.Cylinder.Models;
using Hardware.Cylinder.Services;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Cylinder
{
    [Module(ModuleName = Names.CylinderModule, OnDemand = true)]
    [ModuleDependency(Names.ControlCardLeisaiModule)]
    public class CylinderModule : IModule
    {
        public void OnInitialized(IContainerProvider containerProvider)
        {
            var cylinderManager = containerProvider.Resolve<ICylinderManager>();
            CylinderRegistry.RegisterAllCylinders(cylinderManager);
        }

        public void RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterSingleton<ObservableCollection<CylinderItem>>();
            containerRegistry.RegisterSingleton<ICylinderManager, CylinderManager>();
        }
    }
}
