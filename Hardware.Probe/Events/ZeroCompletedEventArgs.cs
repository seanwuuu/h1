using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Probe.Events
{
    public class ZeroCompletedEventArgs : EventArgs
    {
        /// <summary>
        /// 通道索引
        /// </summary>
        public int ChannelIndex { get; set; }

        /// <summary>
        /// 通道名称（索引字符串）
        /// </summary>
      /// <summary>
        /// 事件发生时间
        /// </summary>
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }
}
