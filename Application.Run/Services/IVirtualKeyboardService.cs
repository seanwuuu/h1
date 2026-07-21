using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace Application.Run.Services
{
    public interface IVirtualKeyboardService
    {
        /// <summary>
        /// 显示键盘，并将输入焦点绑定到指定元素
        /// </summary>
        void Show(FrameworkElement targetElement);

        /// <summary>
        /// 隐藏键盘
        /// </summary>
        void Hide();
    }
}
