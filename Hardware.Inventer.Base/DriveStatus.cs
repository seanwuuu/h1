using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Inventer.Base
{
    public class DriveStatus
    {
        public bool IsRunning { get; set; }      // bit0: 0-停机, 1-运行
        public bool IsReverse { get; set; }      // bit11: 0-正转, 1-反转
        public bool HasFault { get; set; }       // bit2: 0-无故障, 1-有故障
        public bool FrequencyReached { get; set; } // bit3: 0-未达标, 1-达标
        public ushort RawStatusWord { get; set; }
        public DateTime Timestamp { get; set; }

        public override string ToString()
        {
            return $"运行:{IsRunning} 方向:{(IsReverse ? "反转" : "正转")} 故障:{HasFault} 频率达标:{FrequencyReached}";
        }
    }
}
