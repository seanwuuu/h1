using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Handwheel.Services
{
    public interface IHandwheelService : IDisposable
    {
        /// <summary>
        /// 是否已启用（通过页面激活）
        /// </summary>
        bool IsEnabled { get; }

        /// <summary>
        /// 是否正在运行
        /// </summary>
        bool IsRunning { get; }

        /// <summary>
        /// 当前选择的轴 (X=0, Y=1, Z=2)
        /// </summary>
        int SelectedAxis { get; }

        /// <summary>
        /// 当前倍率 (1, 10, 100)
        /// </summary>
        int Multiplier { get; }

        /// <summary>
        /// 启用手轮模块（页面激活时调用）
        /// </summary>
        void Enable();

        /// <summary>
        /// 禁用手轮模块（页面离开时调用）
        /// </summary>
        void Disable();

        /// <summary>
        /// 强制停止手轮运动
        /// </summary>
        void Stop();

        /// <summary>
        /// 触发手轮运动（根据当前轴和倍率）
        /// </summary>
        void Start();
    }
}
