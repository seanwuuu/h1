using Core.Models;
using Hardware.ControlCard.Base;
using Prism.Regions;
using ReactiveUI;
using System.Windows.Input;

namespace Application.Main.ViewModels
{
    /// <summary>Machine IO 翻页：机台 DI/DO 页 + 末页 Grindler OPC。</summary>
    public class MachineIOViewModel : ReactiveObject, INavigationAware
    {
        public IControlCard ControlCard { get; }

        public ICommand LoadedCommand { get; }

        public int CurrentPage { get; set; }

        public int OutCurrentPage { get; set; }

        /// <summary>Input：0..2 机台，3=OPC IN 尾页。</summary>
        private const int MaxInputPage = 3;

        /// <summary>Output：0..1 机台，2=OPC OUT 尾页。</summary>
        private const int MaxOutputPage = 2;

        public ICommand InputPreviousCommand { get; }
        public ICommand InputNextCommand { get; }
        public ICommand OutputPreviousCommand { get; }
        public ICommand OutputNextCommand { get; }

        private IRegionManager RegionManager { get; }

        public MachineIOViewModel(IControlCard controlCard, IRegionManager regionManager)
        {
            ControlCard = controlCard;
            RegionManager = regionManager;

            LoadedCommand = ReactiveCommand.Create(OnRegionManager);
            InputNextCommand = ReactiveCommand.Create(OnInputNextCommand);
            InputPreviousCommand = ReactiveCommand.Create(OnInputPreviousCommand);
            OutputNextCommand = ReactiveCommand.Create(OnOutputNextCommand);
            OutputPreviousCommand = ReactiveCommand.Create(OnOutputPreviousCommand);
        }

        private void NavigateToInputPage(int page)
        {
            string viewName;
            switch (page)
            {
                case 0:
                    viewName = Names.MachineIOFirstInputView;
                    break;
                case 1:
                    viewName = Names.MachineIOSecondInputView;
                    break;
                case 2:
                    viewName = Names.MachineIOThirdInputView;
                    break;
                case 3:
                    viewName = Names.MachineIOPlcInputView;
                    break;
                default:
                    viewName = Names.MachineIOFirstInputView;
                    break;
            }
            RegionManager.RequestNavigate(Names.MachineIOInputRegion, viewName);
        }

        private void NavigateToOutputPage(int page)
        {
            string viewName;
            switch (page)
            {
                case 0:
                    viewName = Names.MachineIOFirstOutputView;
                    break;
                case 1:
                    viewName = Names.MachineIOSecondOutputView;
                    break;
                case 2:
                    viewName = Names.MachineIOPlcOutputView;
                    break;
                default:
                    viewName = Names.MachineIOFirstOutputView;
                    break;
            }
            RegionManager.RequestNavigate(Names.MachineIOOutputRegion, viewName);
        }

        private void OnInputPreviousCommand()
        {
            if (CurrentPage > 0)
            {
                CurrentPage--;
                NavigateToInputPage(CurrentPage);
            }
        }

        private void OnInputNextCommand()
        {
            if (CurrentPage < MaxInputPage)
            {
                CurrentPage++;
                NavigateToInputPage(CurrentPage);
            }
        }

        private void OnOutputPreviousCommand()
        {
            if (OutCurrentPage > 0)
            {
                OutCurrentPage--;
                NavigateToOutputPage(OutCurrentPage);
            }
        }

        private void OnOutputNextCommand()
        {
            if (OutCurrentPage < MaxOutputPage)
            {
                OutCurrentPage++;
                NavigateToOutputPage(OutCurrentPage);
            }
        }

        private bool loaded;

        private void OnRegionManager()
        {
            if (loaded) return;
            RegionManager.RequestNavigate(Names.MachineIOInputRegion, Names.MachineIOFirstInputView);
            RegionManager.RequestNavigate(Names.MachineIOOutputRegion, Names.MachineIOFirstOutputView);
            CurrentPage = 0;
            OutCurrentPage = 0;
            loaded = true;
        }

        public void OnNavigatedTo(NavigationContext navigationContext)
        {
            ControlCard.IsAutoOutputEnabled = false;
        }

        public bool IsNavigationTarget(NavigationContext navigationContext) => true;

        public void OnNavigatedFrom(NavigationContext navigationContext)
        {
            ControlCard.IsAutoOutputEnabled = true;
        }
    }
}
