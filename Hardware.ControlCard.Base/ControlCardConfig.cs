using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
    public class ControlCardConfig
    {
        public ControlCardParameter ControlCardParameter { get; set; } = new ControlCardParameter();
   
        public ushort CardNo { get; set; } = 0;


    }
}
