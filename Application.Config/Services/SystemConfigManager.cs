using Application.Config.Models;
using Application.Share.Config;
using Core.Config;
using Core.Enum;
using Hardware.ControlCard.Base;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Config.Services
{
    class SystemConfigManager : ReactiveObject, ISystemConfigManager
    {
        private SystemConfigModel Config { get; set; }

        public SoftwareConfig SoftwareConfig => Config.SoftwareConfig;

        public ControlCardConfig ControlCardConfig =>Config.ControlCardConfig;

    
        public OMMAxisParams OMMAxisParams =>Config.OMMAxisParams;  

        public TableAxisParams TableAxisParams =>Config.TableAxisParams;

        public DressAxisParams DressAxisParams =>Config.DressAxisParams;

        public DressTurnAxisParams DressTurnAxisParams => Config.DressTurnAxisParams;

        public WheelAxisParams WheelAxisParams =>Config.WheelAxisParams;

        public InnerWaterDoorAxisParams InnerWaterDoorAxisParams =>Config.InnerWaterDoorAxisParams; 

        public OutterDoorAxisParams OutterDoorAxisParams =>Config.OutterDoorAxisParams;

        public OperationConfig OperationConfig => Config.OperationConfig;

        bool _load = false;
        private IConfigManager ConfigManager { get; }

        public void Save()
        {
      
            ConfigManager.Write(ConfigKey.SystemConfig, Config);//序列化
 
        }

        public SystemConfigManager(ConfigManager configManager)
        {
            ConfigManager = configManager;
            Load();
        }

        public void Load()
        {
            if (_load) return;

            Config = ConfigManager.Read<SystemConfigModel>(ConfigKey.SystemConfig);

            if (Config == null)
            {
                Config = new SystemConfigModel();
                ConfigManager.Write(ConfigKey.SystemConfig, Config);//序列化
       
            }

            // 旧「整链演示」键迁移到「跳过真空/探针/实测」
            if (Config.SoftwareConfig != null && Config.SoftwareConfig.EnableOperationDemoShow)
            {
                Config.SoftwareConfig.SkipVacuumProbeMeasure = true;
                Config.SoftwareConfig.EnableOperationDemoShow = false;
            }

            // 旧「跳过真空并屏蔽门禁」键迁移到「仅屏蔽测厚/修刀门禁」（不再自动跳过真空）
            if (Config.SoftwareConfig != null && Config.SoftwareConfig.SkipVacuumBypassPositionGates)
            {
                Config.SoftwareConfig.BypassMeasureDressGates = true;
                Config.SoftwareConfig.SkipVacuumBypassPositionGates = false;
            }

            _load = true;

        }

    }
}
