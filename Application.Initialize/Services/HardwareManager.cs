using Application.Share.Config;
using Application.Share.Init;
using Application.Share.Models;

using Hardware.ControlCard.Base;
using Hardware.Cylinder.Enum;
using Hardware.Cylinder.Services;
using Hardware.Inventer.Base;
using Hardware.Probe.Services;
using Prism.Events;
using Prism.Ioc;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Initialize.Services
{
     class HardwareManager:ReactiveObject ,IHardwareManager
    {
        [Reactive]
        public bool Initialized { get; set; }

        [Reactive]
        public string Message{ get; set; }

      

        public IControlCard ControlCard { get; private set; }

        public IProbeService ProbeService { get; private set; }
        private IEventAggregator EventAggregator { get; }

        private ISystemConfigManager SystemConfigManager { get; }

        public IInventerService InventerService { get; }

        private readonly ICylinderManager CylinderManager;


        public HardwareManager(IEventAggregator eventAggregator,
                               ISystemConfigManager systemConfigManager,
                                IControlCard controlCard,
                                IProbeService probeService,
                                IInventerService inventerService,
                                ICylinderManager cylinderManager,
                               IContainerProvider containerProvider)
        {
            EventAggregator = eventAggregator;
            SystemConfigManager = systemConfigManager;
        
            ControlCard = controlCard;
            ProbeService = probeService;
            InventerService = inventerService;
            CylinderManager = cylinderManager;
        }

        public async Task<InitResult> InitAsync()
        {
            if (Initialized) throw new Exception("重复初始化硬件");

            InitResult result = new InitResult();
            result.Message = "初始化硬件失败";
            result.Success = false;
            await Task.Delay(200);//模拟耗时

       
        
            InventerService.IsHandwareDemoPlatForm = SystemConfigManager.SoftwareConfig.IsHandwareDemoPlatForm;

            Task<bool> controlcardTask = Task.Run(() => ControlCard.InitAsync(SystemConfigManager.ControlCardConfig));
            Task<bool> ProbeTask = Task.Run(() => ProbeService.StartMonitoringAsync());
            InventerService.StartMonitoring(100);

            var boolArray = await Task.WhenAll( controlcardTask, ProbeTask);
            bool temp = boolArray.All(p => p);
            if (temp)
            {
                Initialized = true;
                result.Message = "初始化硬件成功";
                result.Success = true;
                EventAggregator.GetEvent<InitSuccessEvent>().Publish();//通知主窗体跳转
                return result;
            }
            else
            {
               
                string msg = "以下硬件模块初始化失败\r\n";
               
                if (controlcardTask.Result == false)
                {
                    msg += "控制卡模块 ";
                }
                if (ProbeTask.Result == false)
                {
                    msg += "探针模块 ";
                }

                result.Message = msg;
                return result;
            }


        }
    }
}
