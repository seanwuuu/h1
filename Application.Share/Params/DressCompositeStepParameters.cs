using Newtonsoft.Json;                      // 新增
using ReactiveUI.Fody.Helpers;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Share.Params
{
    public class DressCompositeStepParameters
    {
        [JsonProperty]
        public double WheelSpeed { get; set; }

        [JsonProperty]
        public double WheelTouchPosition { get; set; }

        [JsonProperty]
        public double DressSpeed { get; set; }

        [JsonProperty]
        public double DressTurnSpeed { get; set; }

        [JsonProperty]
        public double DressTouchPosition { get; set; }

        [JsonProperty]
        public double DressWear { get; set; }

        [JsonProperty]
        public double DressRapidSpeed { get; set; }

        [JsonProperty]
        public double WheelRapidSpeed { get; set; }

        [JsonProperty]
        public double SafetyGap { get; set; }

        [JsonProperty]
        public int SparkOutTime { get; set; }

        [JsonProperty]
        public double WheelBackPosition { get; set; }

        [JsonIgnore]
        public CancellationToken CancellationToken { get; set; }

        [JsonIgnore]
        public Action<bool> OnCompleted { get; set; }
        [JsonIgnore]
        public Action<string, double> OnProgress { get; set; }
    }
}