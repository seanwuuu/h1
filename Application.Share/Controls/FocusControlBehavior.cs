using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Application.Share.Controls
{
    public static class FocusControlBehavior
    {
        public static readonly DependencyProperty SuppressAutoFocusProperty =
            DependencyProperty.RegisterAttached("SuppressAutoFocus", typeof(bool), typeof(FocusControlBehavior),
                new PropertyMetadata(false, OnSuppressAutoFocusChanged));

        public static bool GetSuppressAutoFocus(DependencyObject obj)
            => (bool)obj.GetValue(SuppressAutoFocusProperty);

        public static void SetSuppressAutoFocus(DependencyObject obj, bool value)
            => obj.SetValue(SuppressAutoFocusProperty, value);

        private static void OnSuppressAutoFocusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is TextBox textBox && (bool)e.NewValue)
            {
                // 默认禁用焦点（阻止 Tab 切换和程序化聚焦）
                textBox.Focusable = false;

                // 订阅鼠标左键按下事件
                textBox.PreviewMouseLeftButtonDown += OnTextBoxPreviewMouseDown;

                // 失去焦点后重新禁用
                textBox.LostFocus += OnTextBoxLostFocus;
            }
        }

        private static void OnTextBoxPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox == null) return;

            // 临时启用焦点
            textBox.Focusable = true;

            // 使用 textBox.Dispatcher 延迟聚焦，确保鼠标事件完全处理完成
            textBox.Dispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Background,
                new Action(() =>
                {
                    if (textBox != null && textBox.Focusable)
                    {
                        textBox.Focus();
                        Keyboard.Focus(textBox);
                    }
                }));
        }

        private static void OnTextBoxLostFocus(object sender, RoutedEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox == null) return;

            // 失去焦点后重新禁用
            textBox.Focusable = false;
            textBox.LostFocus -= OnTextBoxLostFocus;
        }
    }

}
