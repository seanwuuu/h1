using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Enum
{
    public enum ControlCommandValue : ushort
    {
        /// <summary>
        /// 正转运行
        /// </summary>
        RunForward = 1,

        /// <summary>
        /// 反转运行
        /// </summary>
        RunReverse = 2,

        /// <summary>
        /// 正转点动
        /// </summary>
        JogForward = 3,

        /// <summary>
        /// 反转点动
        /// </summary>
        JogReverse = 4,

        /// <summary>
        /// 减速停机
        /// </summary>
        DecelerationStop = 5,

        /// <summary>
        /// 自由停机
        /// </summary>
        FreeStop = 6,

        /// <summary>
        /// 故障复位
        /// </summary>
        FaultReset = 7
    }
}
