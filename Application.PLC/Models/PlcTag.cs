using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.PLC.Models
{
    public class PlcTag
    {
        public string Name { get; set; }
        public string NodeId { get; set; }
        public Type DataType { get; set; }
        public object Value { get; set; }
        public DateTime LastUpdateTime { get; set; }
        public int SamplingInterval { get; set; } = 100;
    }
}
