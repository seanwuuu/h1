using Hardware.Cylinder.Enum;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Cylinder.Models
{
    public class CylinderConfig
    {
        public CylinderType CylinderType { get; set; }
        public SensorType SensorType { get; set; }
        public int MoveDurationMs { get; set; } = 2000;
        public int SensorTimeoutMs { get; set; } = 2000;

        // 有传感器模式：使用两个IO点
        public int? ExtendOutput { get; set; }
        public int? RetractOutput { get; set; }
        public ushort? ExtendSensor { get; set; }
        public ushort? RetractSensor { get; set; }

        // 无传感器模式：使用单个IO点
        public int? SingleOutput { get; set; }

        public string CylinderId => CylinderType.ToString();

        public bool IsDebugNoSensor { get; set; } = false;

        public bool IsNormalClosed { get; set; } = false;

    }
}
