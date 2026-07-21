using Hardware.ControlCard.Base;
using Hardware.Inventer.Base;
using Logger;
using Prism.Ioc;
using Prism.Modularity;
using Prism.Unity;
using Shell.Views;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace Shell
{
    /// <summary>
    /// App.xaml 的交互逻辑
    /// </summary>
    public partial class App : PrismApplication
    {
        public App()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                Logs.LogError((Exception)e.ExceptionObject);
            };

            Current.DispatcherUnhandledException += (s, e) =>
            {
                Logs.LogError(e.Exception);
                e.Handled = true;
            };

            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                Logs.LogError(e.Exception);
                e.SetObserved();
            };
        }

        protected override Window CreateShell()
        {
            return Container.Resolve<ShellView>();
        }

        protected override void RegisterTypes(IContainerRegistry containerRegistry)
        {
        }

        protected override void ConfigureModuleCatalog(IModuleCatalog moduleCatalog)
        {
            base.ConfigureModuleCatalog(moduleCatalog);
            ModuleCatalogConfiguration.Configure(moduleCatalog);
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                var moduleManager = Container.Resolve<IModuleManager>();
                var modules = moduleManager.Modules?.Select(m => $"{m.ModuleName}({m.State})") ?? Enumerable.Empty<string>();
                Logs.LogInfo($"启动应用程序, 已发现模块: {string.Join(", ", modules)}");
            }
            catch (Exception ex)
            {
                Logs.LogError($"启动后枚举模块失败: {ex}");
            }
        }

        private IReadOnlyList<AxisType> GetAxesToDisable()
        {
            var allAxes = Enum.GetValues(typeof(AxisType)).Cast<AxisType>().ToList();
            var exclude = new[] { AxisType.DressTurn, AxisType.InnerWaterDoor, AxisType.OutterDoor };
            return allAxes.Where(a => !exclude.Contains(a)).ToList().AsReadOnly();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                var controlCard = Container.Resolve<IControlCard>();
                if (controlCard != null)
                {
                    foreach (var axis in GetAxesToDisable())
                    {
                        controlCard.AxisEnable(axis, false);
                    }
                }

                var inventer = Container.Resolve<IInventerService>();
                if (inventer != null && inventer.IsRunning)
                {
                    inventer.DecelerationStopAsync();
                }

                base.OnExit(e);
                Logs.LogInfo("关闭应用程序");
            }
            catch (Exception ex)
            {
                Logs.LogError($"关闭应用程序错误 {ex.Message}");
            }
        }
    }
}
