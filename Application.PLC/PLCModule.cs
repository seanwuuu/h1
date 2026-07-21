using Application.PLC.Interfaces;
using Application.PLC.Services;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.PLC
{
    public class PLCModule : IModule
    {
        public void OnInitialized(IContainerProvider containerProvider)
        {
            var plcService = containerProvider.Resolve<IPlcService>();
            plcService.LoadConfigurationAsync().ContinueWith(async t =>
            {
                await plcService.ConnectAsync();
            });
        }

        public void RegisterTypes(IContainerRegistry containerRegistry)
        {
            // 注册 PLC 服务为单例
            containerRegistry.RegisterSingleton<IPlcService, KeyencePlcService>();
        }
    }
}
