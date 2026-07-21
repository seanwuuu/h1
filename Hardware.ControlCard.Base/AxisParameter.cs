using Newtonsoft.Json;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Hardware.ControlCard.Base
{
    [JsonObject(MemberSerialization.OptIn)]
    public class AxisParameter : ReactiveObject
    {
        [JsonProperty]
        [Reactive] public AxisType AxisType { get; set; }
        [JsonProperty]
        [Reactive] public int Type { get; set; }
        [JsonProperty]
        [Reactive] public double Unit { get; set; }
        [JsonProperty]
        [Reactive] public double MinSpeed { get; set; }
        [JsonProperty]
        [Reactive] public double AccSpeed { get; set; }
        [JsonProperty]
        [Reactive] public double DecSpeed { get; set; }
        [JsonProperty]
        [Reactive] public double RunSpeed { get; set; }
        [JsonProperty]
        [Reactive] public double ToZeroSpeed { get; set; }
        [JsonProperty]
        [Reactive] public double CreepSpeed { get; set; }
        [JsonProperty]
        [Reactive] public double  ZeroOffset { get; set; }
        [JsonProperty]
        [Reactive] public ushort ZeroMode { get; set; }
        [JsonProperty]
        [Reactive] public float AxisSoftLimit { get; set; }

        [JsonProperty]
        [Reactive] public float AxisNegSoftLimit { get; set; }

        [JsonProperty]
        [Reactive] public double JogLowSpeed { get; set; }
        [JsonProperty]
        [Reactive] public double JogMiddleSpeed { get; set; }
        [JsonProperty]
        [Reactive] public double JogHighSpeed { get; set; }

    }
}
