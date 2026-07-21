using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Share.Run.Chain
{
    public enum ChainState
    {
        Idle,
        Running,
        Completed,
        Error   // 严重错误后进入
    }
}
