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
   public class MainBottomMenuViewModel:ReactiveObject
  {
        public IRegionManager RegionManager { get; }

        public ICommand NavigationgToVewCommand { get; }

        public MainBottomMenuViewModel(IRegionManager regionManager)
        {
          RegionManager = regionManager;

            NavigationgToVewCommand = ReactiveCommand.Create<string>(OnNavigationgToVewCommand);
        }

        private void OnNavigationgToVewCommand(string view)
        {
            RegionManager.RequestNavigate(Names.MainRegion, view);
        }
    }
}
