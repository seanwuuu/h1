using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Run.SelfGrind.Models
{
    public class SelfGrindLimits
    {
        [JsonProperty("wheelRpmMax")]
        public double WheelRpmMax { get; set; } = 3500;

        [JsonProperty("tableRpmMax")]
        public double TableRpmMax { get; set; } = 60;

        [JsonProperty("escapeSpeedMax")]
        public double EscapeSpeedMax { get; set; } = 1;

        [JsonProperty("wheelOverloadRateMax")]
        public double WheelOverloadRateMax { get; set; } = 20;

        [JsonProperty("wheelOverloadLimitMax")]
        public double WheelOverloadLimitMax { get; set; } = 20;

        [JsonProperty("tableOverloadRateMax")]
        public double TableOverloadRateMax { get; set; } = 40;

        [JsonProperty("tableOverloadLimitMax")]
        public double TableOverloadLimitMax { get; set; } = 40;

        [JsonProperty("grindSpeedMax")]
        public double GrindSpeedMax { get; set; } = 1;

        [JsonProperty("phaseWeights")]
        public SelfGrindPhaseWeights PhaseWeights { get; set; } = new SelfGrindPhaseWeights();
    }
}
