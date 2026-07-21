using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Share.Run.StepAbstractions
{
    public enum StepResult
    {
        Success,
        Failure,        // 一般错误，可清除后继续
        CriticalError   // 严重错误，触发全局停止
    }
}
