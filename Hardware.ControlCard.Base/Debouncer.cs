using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
    public class Debouncer
    {
        private bool _lastState;
        private DateTime _lastTriggerTime;

      
        public bool CheckRisingEdge(bool currentState, int debounceMs)
        {
            bool risingEdge = currentState && !_lastState;
            _lastState = currentState;

            if (!risingEdge)
                return false;

            if ((DateTime.Now - _lastTriggerTime).TotalMilliseconds < debounceMs)
                return false;

            _lastTriggerTime = DateTime.Now;
            return true;
        }

        public void Reset()
        {
            _lastState = false;
            _lastTriggerTime = DateTime.MinValue;
        }
    }
}
