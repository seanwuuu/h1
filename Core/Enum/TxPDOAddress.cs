using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Enum
{
    public enum TxPDOAddress : ushort
    {
        /// <summary>
        /// 状态字 (Status Word)
        /// </summary>
        //StatusWord = 12,

        ///// <summary>
        ///// 输出频率 (Output Frequency)
        ///// </summary>
        //OutputFrequency = 13,

        ///// <summary>
        ///// 故障代码 (Fault Code)
        ///// </summary>
        //FaultCode = 14,

        ///// <summary>
        ///// 输出转矩 (Output Torque)
        ///// </summary>
        //OutputTorque = 15,


        //OutputCurrent = 16
        StatusWord = 20,

        /// <summary>
        /// 输出频率 (Output Frequency)
        /// </summary>
        OutputFrequency = 21,

        /// <summary>
        /// 故障代码 (Fault Code)
        /// </summary>
        FaultCode = 22,

        /// <summary>
        /// 输出转矩 (Output Torque)
        /// </summary>
        OutputTorque = 23,


        OutputCurrent = 24
    }
}
