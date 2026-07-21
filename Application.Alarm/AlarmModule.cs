using Application.Alarm.Service;
using Application.Alarm.Views;
using Prism.Ioc;
using Prism.Modularity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Alarm
{
    public class AlarmModule : IModule
    {
        public void OnInitialized(IContainerProvider containerProvider)
        {
            Task.Run(async () =>
            {
                var alarmService = containerProvider.Resolve<IAlarmService>();
                await alarmService.InitializeAsync();
            });
        }

        public void RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterSingleton<IAlarmService, AlarmService>();
            containerRegistry.RegisterForNavigation<AlarmView>();
        }
    }
}
