using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Run.SelfGrind.Models
{
    public class SelfGrindPhaseWeights
    {
        [JsonProperty("rapidPhaseWeight")]
        public double RapidPhaseWeight { get; set; } = 10;

        [JsonProperty("safetyPhaseWeight")]
        public double SafetyPhaseWeight { get; set; } = 10;

        [JsonProperty("grindPhaseWeight")]
        public double GrindPhaseWeight { get; set; } = 45;

        [JsonProperty("sparkOutPhaseWeight")]
        public double SparkOutPhaseWeight { get; set; } = 15;

        [JsonProperty("escapePhaseWeight")]
        public double EscapePhaseWeight { get; set; } = 10;

        [JsonProperty("wheelHomePhaseWeight")]
        public double WheelHomePhaseWeight { get; set; } = 10;

        public double Total =>
            RapidPhaseWeight
            + SafetyPhaseWeight
            + GrindPhaseWeight
            + SparkOutPhaseWeight
            + EscapePhaseWeight
            + WheelHomePhaseWeight;

        public double WeightFor(TableRepairWorkflowStep step)
        {
            switch (step)
            {
                case TableRepairWorkflowStep.Rapid:
                    return RapidPhaseWeight;
                case TableRepairWorkflowStep.Safety:
                    return SafetyPhaseWeight;
                case TableRepairWorkflowStep.Grind:
                    return GrindPhaseWeight;
                case TableRepairWorkflowStep.SparkOut:
                    return SparkOutPhaseWeight;
                case TableRepairWorkflowStep.Escape:
                    return EscapePhaseWeight;
                case TableRepairWorkflowStep.WheelHome:
                    return WheelHomePhaseWeight;
                default:
                    return 0;
            }
        }
    }
}
