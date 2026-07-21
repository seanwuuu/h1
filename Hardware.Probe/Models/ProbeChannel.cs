using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Probe.Models
{
    public class ProbeChannel : ReactiveObject
    {
        /// <summary>
        /// 通道索引 (0-3)
        /// </summary>
        [Reactive]
        public int Index { get; set; }

        /// <summary>
        /// 当前测量值
        /// </summary>
        [Reactive]
        public double CurrentValue { get; set; }

        /// <summary>
        /// 上一次测量值
        /// </summary>
        [Reactive]
        public double LastValue { get; set; }

        /// <summary>
        /// 是否启用
        /// </summary>
        [Reactive]
        public bool IsEnabled { get; set; } = true;


        [Reactive]
        public int PresetValue { get; set; }   // 用于 UI 绑定的预设值


        /// <summary>
        /// 单位
        /// </summary>
        [Reactive]
        public string Unit { get; set; } = "um";

        /// <summary>
        /// 更新测量值
        /// </summary>
        public void UpdateValue(double value)
        {
            LastValue = CurrentValue;
            CurrentValue = value;
        }
    }
}
