using Application.Run.ViewModels;
using Application.Run.Views;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace Application.Run.Services
{
    public class VirtualKeyboardService : IVirtualKeyboardService
    {
        private Window _keyboardWindow;
        private VirtualKeyboard _keyboardControl;

        public void Show(FrameworkElement targetElement)
        {
            // 设置 ViewModel 的静态输入元素
            VirtualKeyboardViewModel.CurrentInputElement = targetElement;

            if (_keyboardWindow == null)
            {
                _keyboardControl = new VirtualKeyboard();
                _keyboardWindow = new Window
                {
                    WindowStyle = WindowStyle.None,
                    ShowInTaskbar = false,
                    Topmost = true,
                    Width = 660,
                    Height = 160,
                    AllowsTransparency = true,
                    ShowActivated = false,
                    Background = System.Windows.Media.Brushes.Transparent,
                    ResizeMode = ResizeMode.CanResizeWithGrip,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Content = _keyboardControl
                };
                // 订阅 ViewModel 的关闭请求
                _keyboardControl.ViewModel.HideKeyboardRequest += Hide;
                // 支持拖拽移动
                _keyboardControl.MouseLeftButtonDown += (s, e) =>
                {
                    if (e.ClickCount == 1)
                        _keyboardWindow.DragMove();
                };
            }

            // 可选：根据目标元素调整键盘位置
            PositionKeyboard(targetElement);
            _keyboardWindow.Show();
        }

        public void Hide()
        {
            _keyboardWindow?.Hide();
        }

        private void PositionKeyboard(FrameworkElement targetElement)
        {
            if (targetElement == null) return;
            var targetPoint = targetElement.PointToScreen(new Point(0, 0));
            double screenHeight = SystemParameters.PrimaryScreenHeight;
            double keyboardHeight = _keyboardWindow.Height;
            double top = targetPoint.Y + targetElement.ActualHeight + 5;
            if (top + keyboardHeight > screenHeight)
                top = targetPoint.Y - keyboardHeight - 5;
            _keyboardWindow.Top = top;
            _keyboardWindow.Left = targetPoint.X;
        }
    }
}
