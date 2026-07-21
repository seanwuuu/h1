
using Hardware.ControlCard.Base;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Share.Config
{
    public interface ISystemConfigManager
    {
        void Load();

       void Save();

        SoftwareConfig SoftwareConfig { get; }

        ControlCardConfig ControlCardConfig { get; }

        OMMAxisParams OMMAxisParams { get; }

        TableAxisParams TableAxisParams { get; }

        DressAxisParams DressAxisParams { get; }

        DressTurnAxisParams DressTurnAxisParams { get; }

        WheelAxisParams WheelAxisParams { get; }


        InnerWaterDoorAxisParams InnerWaterDoorAxisParams { get; }


        OutterDoorAxisParams OutterDoorAxisParams { get; }

        OperationConfig OperationConfig { get; }


    }
}
