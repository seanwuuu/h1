using Hardware.Cylinder.Enum;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hardware.Cylinder.Models
{
    public class CylinderStatus : ReactiveObject
    {

        [Reactive]
        public bool IsExtended { get; set; }
        [Reactive]
        public bool IsRetracted { get; set; }
        [Reactive]
        public bool IsBusy { get; set; }
        [Reactive]
        public bool IsFaulted { get; set; }
        [Reactive]
        public CylinderFaultReason FaultReason { get; set; }
        [Reactive]
        public string StatusMessage { get; set; } = "就绪";
        [Reactive]
        public bool HasSensor { get; set; }
    }
}
