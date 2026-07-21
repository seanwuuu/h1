using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Run.SelfGrind.Models
{
    public class SelfGrindMessages
    {
        [JsonProperty]
        public string GrindAmountExceedsConfirm { get; set; } =
            "研磨量超过推荐值，有磨穿风险，是否继续？";

        [JsonProperty]
        public string RunConditionUnsafe { get; set; } =
            "所填数值不安全，不能运行";

        [JsonProperty]
        public string CloseConfirmWhileRunning { get; set; } =
            "当前正在运行，是否确定关闭？";

        [JsonProperty]
        public string CloseConfirmWhilePaused { get; set; } =
            "当前机器正在待机，是否确定关闭？";

        [JsonProperty]
        public string ProcessCompleteText { get; set; } = "Complete!";
    }
}
