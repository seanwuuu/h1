using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Application.Run.ViewModels
{
    public class VirtualKeyboardViewModel : ReactiveObject
    {
        // 静态属性，用于跨实例共享当前输入元素（因为服务是单例，但控件可能重建）
        public static FrameworkElement CurrentInputElement { get; set; }

        [Reactive] public bool IsCapsLock { get; set; }
        [Reactive] public bool IsKeyboardVisible { get; set; }

        public ICommand KeyCommand { get; }
        public ICommand BackspaceCommand { get; }
        public ICommand EnterCommand { get; }
        public ICommand SpaceCommand { get; }
        public ICommand ToggleCapsLockCommand { get; }
        public ICommand CloseKeyboardCommand { get; }

        public event Action HideKeyboardRequest;

        public VirtualKeyboardViewModel()
        {
            KeyCommand = ReactiveCommand.Create<string>(OnKey);
            BackspaceCommand = ReactiveCommand.Create(OnBackspace);
            EnterCommand = ReactiveCommand.Create(OnEnter);
            SpaceCommand = ReactiveCommand.Create(() => OnKey(" "));
            ToggleCapsLockCommand = ReactiveCommand.Create(OnToggleCapsLock);
            CloseKeyboardCommand = ReactiveCommand.Create(CloseKeyboard);
        }

        private void OnKey(string key)
        {
            if (CurrentInputElement == null) return;
            string finalKey = char.IsLetter(key[0]) && IsCapsLock ? key.ToUpper() : key.ToLower();
            InsertText(finalKey);
        }

        private void OnBackspace()
        {
            if (CurrentInputElement == null) return;
            DeleteBackward();
        }

        private void OnEnter()
        {
            // 按回车键：清除焦点并关闭键盘
            ClearFocusAndClose();
        }

        private void OnToggleCapsLock()
        {
            IsCapsLock = !IsCapsLock;
        }

        private void CloseKeyboard()
        {
            ClearFocusAndClose();
        }

        private void ClearFocusAndClose()
        {
            // 1. 清除当前输入元素的焦点
            ClearFocus();

            // 2. 清除静态引用
            CurrentInputElement = null;

            // 3. 隐藏键盘
            IsKeyboardVisible = false;

            // 4. 触发事件通知视图关闭键盘
            HideKeyboardRequest?.Invoke();

            // 5. 记录日志（可选）
            System.Diagnostics.Debug.WriteLine("虚拟键盘已关闭，焦点已清除");
        }

        private void ClearFocus()
        {
            try
            {
                // 方法1：清除键盘焦点
                Keyboard.ClearFocus();

                // 方法2：将焦点设置到当前窗口（使用完全限定名称）
                var window = System.Windows.Application.Current?.Windows.OfType<Window>()
                    .FirstOrDefault(w => w.IsActive) ?? System.Windows.Application.Current?.MainWindow;
                if (window != null)
                {
                    window.Focusable = true;
                    window.Focus();
                }

                // 方法3：使用 FocusManager 清除焦点
                FocusManager.SetFocusedElement(null, null);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"清除焦点失败: {ex.Message}");
            }
        }

        private void InsertText(string text)
        {
            if (CurrentInputElement is TextBox tb)
            {
                tb.Focus();
                int caret = tb.CaretIndex;
                if (tb.SelectionLength > 0)
                {
                    tb.Text = tb.Text.Remove(tb.SelectionStart, tb.SelectionLength);
                    caret = tb.SelectionStart;
                }
                tb.Text = tb.Text.Insert(caret, text);
                tb.CaretIndex = caret + text.Length;
            }
            else if (CurrentInputElement is PasswordBox pb)
            {
                pb.Focus();
                pb.Password += text;
            }
        }

        private void DeleteBackward()
        {
            if (CurrentInputElement is TextBox tb)
            {
                tb.Focus();
                if (tb.SelectionLength > 0)
                {
                    int start = tb.SelectionStart;
                    tb.Text = tb.Text.Remove(start, tb.SelectionLength);
                    tb.CaretIndex = Math.Min(start, tb.Text.Length);
                }
                else if (tb.CaretIndex > 0)
                {
                    int newPos = tb.CaretIndex - 1;
                    tb.Text = tb.Text.Remove(newPos, 1);
                    tb.CaretIndex = newPos;
                }
            }
            else if (CurrentInputElement is PasswordBox pb)
            {
                pb.Focus();
                if (pb.Password.Length > 0)
                    pb.Password = pb.Password.Substring(0, pb.Password.Length - 1);
            }
        }
    }
}