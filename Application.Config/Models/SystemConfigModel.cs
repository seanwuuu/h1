using Application.Share.Config;

using Hardware.ControlCard.Base;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Config.Models
{
    public class SystemConfigModel
    {

        public SoftwareConfig SoftwareConfig { get; set; } = new SoftwareConfig();
        /// <summary>
      


        public ControlCardConfig ControlCardConfig { get; set; } = new ControlCardConfig();

        


        public OMMAxisParams OMMAxisParams { get; set; } = new OMMAxisParams()
        {

            等待位 = 6000,
            开阀测量位 = 17000,
            开阀变速位 = 29000,
            最终测量位 = 38000
        };


        public TableAxisParams TableAxisParams { get; set; } = new TableAxisParams()
        {

            等待位 = 6000,
            壹号正角度 = 17000,
            壹号负角度 = 29000,
            贰号正角度 = 17000,
            贰号负角度 = 29000,
            叁号正角度 = 17000,
            叁号负角度 = 29000
        };


        public DressAxisParams DressAxisParams { get; set; } = new DressAxisParams()
        {
            等待位 = 6000,
            工作位 = 12000
        };

        public DressTurnAxisParams DressTurnAxisParams { get; set; } = new DressTurnAxisParams()
        {
            等待位 = 6000
           
        };


        public WheelAxisParams WheelAxisParams { get; set; } = new WheelAxisParams()
        {
            等待位 = 6000
        };

        public InnerWaterDoorAxisParams InnerWaterDoorAxisParams { get; set; } = new InnerWaterDoorAxisParams()
        {
            等待位 = 0,
            工作位 = 12000
        };

        public OutterDoorAxisParams OutterDoorAxisParams { get; set; } = new OutterDoorAxisParams()
        {
            等待位 = 0,
            工作位 = 9000
        };

        public OperationConfig OperationConfig { get; set; } = new OperationConfig();
    }
}