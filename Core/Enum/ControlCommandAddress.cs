using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Enum
{
    public enum ControlCommandAddress : ushort
    {
        /// <summary>
        /// 控制命令寄存器 (写)
        /// </summary>
        ControlCommand = 0,

        /// <summary>
        /// 写入频率寄存器
        /// </summary>
        WrittenFrequency = 1,

        AcceTime = 2,

        DeceTime = 3,

        Probe1Zero = 4,

        Probe2Zero = 5,

        Probe3Zero = 6,

        Probe4Zero = 7


    }
}
