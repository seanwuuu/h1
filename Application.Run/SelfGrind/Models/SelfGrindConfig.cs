using Newtonsoft.Json;

namespace Application.Run.SelfGrind.Models
{
    /// <summary>一键修台运行条件（持久化至 SelfGrindConfig.json）。</summary>
    public class SelfGrindConfig
    {
        /// <summary>砂轮主轴转速，单位 r/min。切削与 Spark Out 阶段使用。</summary>
        [JsonProperty]
        public double WheelRpm { get; set; }

        /// <summary>工作台转速，单位 r/min。默认 200。</summary>
        [JsonProperty]
        public double TableRpm { get; set; } = 200;

        /// <summary>Escape 退刀 Z 轴速度，距零点 um/s。</summary>
        [JsonProperty]
        public double EscapeSpeed { get; set; }

        /// <summary>Escape 退刀距离，距零点 um。</summary>
        [JsonProperty]
        public double EscapeDistance { get; set; }

        /// <summary>砂轮过载率（UI/监控，单位 %）。</summary>
        [JsonProperty]
        public double WheelOverloadRate { get; set; }

        /// <summary>工作台过载率（UI/监控，单位 %）。</summary>
        [JsonProperty]
        public double TableOverloadRate { get; set; }

        /// <summary>砂轮过载限制值；Normal 模式任意阶段超限强制 2mm/s 回零，单位 %。</summary>
        [JsonProperty]
        public double WheelOverloadLimit { get; set; }

        /// <summary>工作台过载限制值；Normal 模式任意阶段超限强制 2mm/s 回零，单位 %。</summary>
        [JsonProperty]
        public double TableOverloadLimit { get; set; }

        /// <summary>UI/Config 保留字段；正式与 Debug Workflow 均不使用。</summary>
        [JsonProperty]
        public double OverloadStabilizeSeconds { get; set; }

        /// <summary>切削阶段 Z 轴速度，距零点 um/s。默认 1。</summary>
        [JsonProperty]
        public double GrindSpeed { get; set; }

        /// <summary>研磨等待时间（UI 联动：研磨量÷加工速度），单位 s；Workflow 切削不由该字段 Delay。</summary>
        [JsonProperty]
        public double GrindWaitSeconds { get; set; }

        /// <summary>Spark Out 空转时长，单位 s。</summary>
        [JsonProperty]
        public double SparkOutSeconds { get; set; }

        /// <summary>快进阶段 Z 轴速度，距零点 um/s。原样 SetSpeed，默认 10000（等价 10 mm/s）。</summary>
        [JsonProperty]
        public double RapidMoveSpeed { get; set; } = 10000;

        /// <summary>安全阶段 Z 轴速度，距零点 um/s。默认 10。</summary>
        [JsonProperty]
        public double SafetyGapSpeed { get; set; } = 10;

        /// <summary>安全阶段结束缓冲：D = B − 本值，距零点 um。默认 20。</summary>
        [JsonProperty]
        public double SafetyEndBuffer { get; set; } = 20;

        /// <summary>D 点上方停距，距零点 um；快进终点 C = D − 本值，Safety 段长度 = 本值。默认 1000（1 mm）。</summary>
        [JsonProperty]
        public double RapidApproachOffset { get; set; } = 1000;

        /// <summary>标定 A，距零点 um。</summary>
        [JsonProperty]
        public double A { get; set; }

        /// <summary>标定 B（安全接触高度），距零点 um。</summary>
        [JsonProperty]
        public double B { get; set; }

        /// <summary>一次换三个台面；影响推荐研磨量 Δ（200/60）。</summary>
        [JsonProperty]
        public bool ReplaceAllThreeTables { get; set; } = true;
    }
}