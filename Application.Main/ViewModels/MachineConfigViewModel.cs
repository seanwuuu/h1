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
   public class MachineConfigViewModel:ReactiveObject
    {
        public ICommand LoadedCommand { get; }

        public ICommand NavigatonToViewCommand { get; }

        private IRegionManager RegionManager { get; }

        public MachineConfigViewModel(IRegionManager regionManager)
        {
            RegionManager = regionManager;

            NavigatonToViewCommand = ReactiveCommand.Create<string>(OnNavigatonToViewCommand);

            LoadedCommand = ReactiveCommand.Create(OnRegionManager);
        }


        private void OnNavigatonToViewCommand(string view)
        {
            RegionManager.RequestNavigate(Names.MachineConfigRegion, view);
        }

        private bool loaded = false;
        private void OnRegionManager()
        {
            if (loaded) return;
            RegionManager.RequestNavigate(Names.MachineConfigRegion, Names.MachineConfigOption1View);
            loaded = true;
        }
    }
}
