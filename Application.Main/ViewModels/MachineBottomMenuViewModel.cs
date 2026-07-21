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
    public class MachineBottomMenuViewModel:ReactiveObject
    {

        public IRegionManager RegionManager { get; }

        public ICommand NavigationgToVewCommand { get; }

        public MachineBottomMenuViewModel(IRegionManager regionManager)
        {
            RegionManager = regionManager;

            NavigationgToVewCommand = ReactiveCommand.Create<string>(OnNavigationgToVewCommand);
        }

        private void OnNavigationgToVewCommand(string view)
        {
            if(view == Names.RunView)
            {
                RegionManager.RequestNavigate("BottomMenuRegion", "MainBottomMenuView");
            }
            RegionManager.RequestNavigate(Names.MainRegion, view);
        }
    }
}
