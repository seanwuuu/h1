
using Application.Share.Init;
using Application.Share.Login;
using Core.Models;
using Prism.Events;
using Prism.Modularity;
using Prism.Regions;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;

namespace Application.Initialize.ViewModels
{
    public class InitViewModel : ReactiveObject
    {
        [Reactive]
        public string Message { get; set; }
        public ICommand LoadedCommand { get; }

        public ICommand OpenMainViewCommand { get; }

        public ICommand InitializeCommand { get; }

        private IHardwareManager HardwareManager { get; }

        private ISession Session { get; }

        private IModuleManager ModuleManager { get; }
        private IRegionManager RegionManager { get; }


        public InitViewModel(
            IHardwareManager hardwareManager,

            IRegionManager regionManager,

            IModuleManager moduleManager,


            ISession session
            )
        {
            HardwareManager = hardwareManager;

            RegionManager = regionManager;

            ModuleManager = moduleManager;

  

            Session = session;

            LoadedCommand = ReactiveCommand.Create(OnLoadedCommandAsync);

            OpenMainViewCommand = ReactiveCommand.Create(OnOpenMainViewCommand);

            InitializeCommand =  ReactiveCommand.CreateFromTask(OnLoadedCommandAsync);

   
        }

        private void OnOpenMainViewCommand()
        {
            ModuleManager.LoadModule(Names.MainModule);
            RegionManager.RequestNavigate(Names.ShellRegion, Names.MainView);
        }

        private async Task OnLoadedCommandAsync()
        {

            Rect WorkArea = SystemParameters.WorkArea;

            Session.MainWindow.Left = (WorkArea.Width - Session.MainWindow.ActualWidth) / 2 + WorkArea.Left;
            Session.MainWindow.Top = (WorkArea.Top - Session.MainWindow.ActualHeight) / 2 + WorkArea.Top;
            Session.MainWindow.WindowState = WindowState.Maximized;



            if (!HardwareManager.Initialized)
            {
                Message = "正在初始化所有硬件...";
                var result = await HardwareManager.InitAsync();//真正加载硬件
                if (result.Success)
                {
                    ModuleManager.LoadModule(Names.MainModule);
                    RegionManager.RequestNavigate(Names.ShellRegion, Names.MainView);
                }
                else
                {
                    Message = result.Message;
                }
            }

        }
    }

}
