using Application.Share.Models;
using Core.Models;
using Database.Base.Models;
using Logger;
using Prism.Events;
using Prism.Modularity;
using Prism.Regions;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Shell.ViewModels
{
    public class ShellViewModel:ReactiveObject
    {
        public ICommand LoadedCommand { get; }

        private  IRegionManager RegionManager { get; }

        private IEventAggregator EventAggregator { get; }

        private IModuleManager  ModuleManager { get; }
        public ShellViewModel(
            IRegionManager regionManager,
            IEventAggregator eventAggregator,
            IModuleManager moduleManager
            )
        {
            RegionManager = regionManager;
            
            EventAggregator = eventAggregator;

            ModuleManager = moduleManager;

            LoadedCommand = ReactiveCommand.Create(OnLoadedCommand);
        }

        private void OnLoadedCommand()
        {
            try
            {
                if (!RegionManager.Regions.ContainsRegionWithName(Names.ShellRegion))
                {
                    Logs.LogError($"区域未注册: {Names.ShellRegion}");
                    return;
                }

                RegionManager.RequestNavigate(Names.ShellRegion, Names.LoginView, NavigationResult);
            }
            catch (Exception ex)
            {
                Logs.LogError($"导航到登录页失败: {ex}");
            }

            EventAggregator.GetEvent<LoginEvent>().Subscribe(LoginSuccess,ThreadOption.UIThread);
            EventAggregator.GetEvent<InitSuccessEvent>().Subscribe(InitSuccess,ThreadOption.UIThread);
            EventAggregator.GetEvent<LogoutEvent>().Subscribe(Logout,ThreadOption.UIThread);
        }

        private void NavigationResult(NavigationResult result)
        {
            if (result?.Result == true)
            {
                Logs.LogInfo($"导航成功: {result.Context?.Uri}");
                return;
            }

            var error = result?.Error?.ToString() ?? "未知错误（视图可能未注册，请确认 Application.Login.dll 等模块已复制到输出目录）";
            Logs.LogError($"导航失败: {result?.Context?.Uri}, {error}");
        }

        private void Logout()
        {
            RegionManager.RequestNavigate(Names.ShellRegion, Names.LoginView);
            Window mainWindow = System.Windows.Application.Current.MainWindow;
            mainWindow.Width = 350;
            mainWindow.Height = 500;
            Rect workArea = SystemParameters.WorkArea;
            mainWindow.Left = (workArea.Width - mainWindow.Width) / 2 + workArea.Left;
            mainWindow.Top = (workArea.Height - mainWindow.Height) / 2 + workArea.Top;
            mainWindow.WindowState = WindowState.Normal;


        
  
        }
        private bool IsHardwareInitialized = false;
        private void InitSuccess()
        {
            IsHardwareInitialized = true;
        }

        private void LoginSuccess(UserEntity user)
        {
            try
            {
                if (IsHardwareInitialized)
                {
                    ModuleManager.LoadModule(Names.MainModule);
                    RegionManager.RequestNavigate(Names.ShellRegion, Names.MainView, NavigationResult);
                }
                else
                {
                    ModuleManager.LoadModule(Names.InitModule);
                    RegionManager.RequestNavigate(Names.ShellRegion, Names.InitView, NavigationResult);
                }
            }
            catch (Exception ex)
            {
                Logs.LogError($"登录后导航失败: {ex}");
            }
        }
    }
}
