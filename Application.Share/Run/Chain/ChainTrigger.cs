using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Share.Run.Chain
{
    public enum ChainTrigger
    {
        Start,
        Pause,
        Resume,
        Stop,
        Complete,
        CriticalError
    }
}
