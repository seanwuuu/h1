using Logger;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
    public class ButtonEventDetector
    {
        private readonly Func<bool> _getCurrentState;
        private readonly Action _onPressed;
        private readonly Debouncer _debouncer;
        private readonly int _debounceMs;

      
        public ButtonEventDetector(Func<bool> getCurrentState, Action onPressed, int debounceMs = 50) // 设置默认值为 50
        {
            _getCurrentState = getCurrentState;
            _onPressed = onPressed;
            _debounceMs = debounceMs;
            _debouncer = new Debouncer();
        }

        public void CheckAndTrigger()
        {
            bool current = _getCurrentState();

            if (_debouncer.CheckRisingEdge(current, _debounceMs))
            {
                try
                {
                    _onPressed?.Invoke();
                }
                catch (Exception ex)
                {
                    Logs.LogError($"按钮事件处理异常: {ex.Message}");
                }
            }
        }
    }
}
