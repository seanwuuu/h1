using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Handwheel.Models
{
    public class HandwheelState
    {
        /// <summary>
        /// 轴索引: 0=X, 1=Y, 2=Z
        /// </summary>
        public int Axis { get; set; }

        /// <summary>
        /// 倍率: 1, 10, 100
        /// </summary>
        public int Multiplier { get; set; }
    }
}
