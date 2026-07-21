using Core.Models;
using Hardware.Serial.Base;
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
    public class MachineCommViewModel:ReactiveObject
    {
        public ICommand LoadedCommand { get; }

        private  IModbusRtuService ModbusService;

        public ICommand NavigatonToViewCommand { get; }

        private IRegionManager RegionManager { get; }

        public MachineCommViewModel(IRegionManager regionManager,
                                    IModbusRtuService modbusService)
        {
            RegionManager = regionManager;

            ModbusService = modbusService;

            NavigatonToViewCommand = ReactiveCommand.Create<string>(OnNavigatonToViewCommand);

            LoadedCommand = ReactiveCommand.Create(OnRegionManager);
        }

        private void OnNavigatonToViewCommand(string view)
        {
            RegionManager.RequestNavigate(Names.MachineCommRegion, view);
        }

        private bool loaded = false;
        private void OnRegionManager()
        {
            if (loaded) return;
            RegionManager.RequestNavigate(Names.MachineCommRegion, Names.MachineCommServoView);
            loaded = true;
        }

    }
}
