using Core.Models;
using Prism.Regions;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Application.Main.ViewModels
{
   public class MachineDeviceViewModel:ReactiveObject
    {
        public IRegionManager RegionManager { get; }

        public ICommand NavigationgToVewCommand { get; }

        public ICommand LoadedCommand { get; }

        public MachineDeviceViewModel(IRegionManager regionManager)
        {
            RegionManager = regionManager;

            LoadedCommand = ReactiveCommand.Create(OnRegionManager);

            NavigationgToVewCommand = ReactiveCommand.Create<string>(OnNavigationgToVewCommand);
        }

        private void OnNavigationgToVewCommand(string view)
        {
           
            RegionManager.RequestNavigate(Names.MachineDeviceRegion, view);

        }

        private bool loaded = false;
        private void OnRegionManager()
        {
            if (loaded) return;
            RegionManager.RequestNavigate(Names.MachineDeviceRegion, Names.MachineDeviceAnalogView);
           
           
            loaded = true;
        }


    }
}
