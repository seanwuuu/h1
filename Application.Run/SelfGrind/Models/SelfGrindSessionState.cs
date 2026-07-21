using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Run.SelfGrind.Models
{
    public enum SelfGrindSessionState
    {
        Idle,
        Running,
        Paused,
        Completed,
        Failed
    }
}
