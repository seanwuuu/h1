using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Share.Run.StepAbstractions
{
    public enum StepState
    {
        Pending,
        Executing,
        Completed,
        Failed
    }
}
