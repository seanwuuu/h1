using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.PLC.Models
{
    public class PlcNode
    {
        public string NodeId { get; set; }
        public string DisplayName { get; set; }
        public string BrowseName { get; set; }
        public string DataType { get; set; }
        public object Value { get; set; }
        public bool IsWritable { get; set; }
        public List<PlcNode> Children { get; set; } = new List<PlcNode>();
    }
}
