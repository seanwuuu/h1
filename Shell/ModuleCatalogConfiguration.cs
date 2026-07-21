using Application.Alarm;
using Application.Login;
using Application.PLC;
using Application.Recipe;
using Application.Workflow;
using Core;
using Core.Models;
using Database.Sqlite;
using Hardware.Handwheel;
using Hardware.Inventer.Base;
using Hardware.ModbusTcp.Base;
using Hardware.Serial.Base;
using Prism.Modularity;

namespace Shell
{
    /// <summary>
    /// 按需模块用字符串注册，避免启动时在 ConfigureModuleCatalog 加载 Application.Run 等大程序集。
    /// </summary>
    internal static class ModuleCatalogConfiguration
    {
        private const string Version = "Version=1.0.0.0, Culture=neutral, PublicKeyToken=null";

        internal static void Configure(IModuleCatalog moduleCatalog)
        {
            moduleCatalog.AddModule<CoreModule>();
            moduleCatalog.AddModule<SqliteModule>();
            moduleCatalog.AddModule<LoginModule>();
            moduleCatalog.AddModule<InventerModule>();
            moduleCatalog.AddModule<SerialBaseModule>();
            moduleCatalog.AddModule<ModbusTcpBaseModule>();
            moduleCatalog.AddModule<HandwheelModule>();
            moduleCatalog.AddModule<AlarmModule>();
            moduleCatalog.AddModule<RecipeModule>();
            moduleCatalog.AddModule<PLCModule>();
            moduleCatalog.AddModule<WorkflowModule>();

            AddOnDemand(moduleCatalog, Names.ConfigModule,
                $"Application.Config.ConfigModule, Application.Config, {Version}");

            AddOnDemand(moduleCatalog, Names.ControlCardLeisaiModule,
                $"Hardware.ControlCard.LeiSai.ControlCardLeisaiModuleL, Hardware.ControlCard.LeiSai, {Version}");

            AddOnDemand(moduleCatalog, Names.CylinderModule,
                $"Hardware.Cylinder.CylinderModule, Hardware.Cylinder, {Version}",
                Names.ControlCardLeisaiModule);

            AddOnDemand(moduleCatalog, Names.ProbeModule,
                $"Hardware.Probe.ProbeModule, Hardware.Probe, {Version}");

            AddOnDemand(moduleCatalog, Names.InitModule,
                $"Application.Initialize.InitModule, Application.Initialize, {Version}",
                Names.ConfigModule, Names.ControlCardLeisaiModule, Names.CylinderModule, Names.ProbeModule);

            AddOnDemand(moduleCatalog, Names.RunModule,
                $"Application.Run.RunModule, Application.Run, {Version}",
                Names.WorkflowModule);

            AddOnDemand(moduleCatalog, Names.MainModule,
                $"Application.Main.MainModule, Application.Main, {Version}",
                Names.RunModule);
        }

        private static void AddOnDemand(
            IModuleCatalog moduleCatalog,
            string moduleName,
            string moduleType,
            params string[] dependsOn)
        {
            var info = new ModuleInfo
            {
                ModuleName = moduleName,
                ModuleType = moduleType,
                InitializationMode = InitializationMode.OnDemand
            };

            if (dependsOn != null)
            {
                foreach (var dep in dependsOn)
                {
                    info.DependsOn.Add(dep);
                }
            }

            moduleCatalog.AddModule(info);
        }
    }
}
