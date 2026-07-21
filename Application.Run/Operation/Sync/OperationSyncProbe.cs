using Application.Recipe.Models;
using Hardware.Probe.Services;
using Logger;

namespace Application.Run.Operation.Sync
{
    /// <summary>单次探针采样：四通道原始值与三片差分厚度。</summary>
    public sealed class ProbeAngleSample
    {
        /// <summary>通道 0..2 原始读数（μm，片+台）。</summary>
        public double Ch1 { get; set; }
        public double Ch2 { get; set; }
        public double Ch3 { get; set; }
        /// <summary>通道 3：齿面到台面（H）。</summary>
        public double Ch4 { get; set; }

        /// <summary>三片厚度 = 通道0/1/2 − 通道3。</summary>
        public double Thick1 { get; set; }
        public double Thick2 { get; set; }
        public double Thick3 { get; set; }

        /// <summary>通过 ValidateForMeasure 校验。</summary>
        public bool IsValid { get; set; }

        public string ValidationReason { get; set; }

        public bool Ch4Valid => ProbeSampleValidation.IsPlausibleChannel(Ch4);

        public int ValidThickCount
        {
            get
            {
                int n = 0;
                if (Thick1 > 0) n++;
                if (Thick2 > 0) n++;
                if (Thick3 > 0) n++;
                return n;
            }
        }
    }

    /// <summary>探针同步读数：四通道差分片厚（非四通道取 max）。</summary>
    public class OperationSyncProbe
    {
        private readonly IProbeService _probeService;

        public OperationSyncProbe(IProbeService probeService)
        {
            _probeService = probeService;
        }

        /// <summary>打四通道与三片厚快照 log（统一通道 0~3 命名）。</summary>
        public void LogChannelSnapshot(string tag, string context = null)
        {
            if (!_probeService.IsInitialized)
            {
                Logs.LogWarning($"[SyncProbe] {tag} 探针未初始化{(context == null ? "" : " " + context)}");
                return;
            }

            var sample = PeekAngleSample();
            var t0 = sample.Thick1;
            var t1 = sample.Thick2;
            var t2 = sample.Thick3;
            var valid = (t0 > 0 ? 1 : 0) + (t1 > 0 ? 1 : 0) + (t2 > 0 ? 1 : 0);
            var ctx = string.IsNullOrEmpty(context) ? "" : $" {context}";

            Logs.LogInfo(
                $"[SyncProbe] {tag}{ctx} 通道0={sample.Ch1:F2} 通道1={sample.Ch2:F2} 通道2={sample.Ch3:F2} 通道3={sample.Ch4:F2} " +
                $"片厚0={t0:F2} 片厚1={t1:F2} 片厚2={t2:F2} 有效={valid}/3");
        }

        /// <summary>读四通道构建样本（不打 log）。</summary>
        public ProbeAngleSample PeekAngleSample()
        {
            if (!_probeService.IsInitialized)
                return null;

            var ch1 = _probeService.GetCurrentValue(0);
            var ch2 = _probeService.GetCurrentValue(1);
            var ch3 = _probeService.GetCurrentValue(2);
            var ch4 = _probeService.GetCurrentValue(3);

            return new ProbeAngleSample
            {
                Ch1 = ch1,
                Ch2 = ch2,
                Ch3 = ch3,
                Ch4 = ch4,
                Thick1 = ch1 - ch4,
                Thick2 = ch2 - ch4,
                Thick3 = ch3 - ch4
            };
        }

        /// <summary>读四通道并计算三片厚（通道0/1/2 − 通道3）。未初始化返回 null。</summary>
        public ProbeAngleSample ReadAngleSample(string logTag = "采样", string logContext = null)
        {
            var sample = PeekAngleSample();
            if (sample == null)
            {
                Logs.LogWarning("[SyncProbe] 探针未初始化");
                return null;
            }

            if (!sample.Ch4Valid)
                Logs.LogWarning($"[SyncProbe] 通道3(齿到台面)无效: {sample.Ch4:F2}");

            LogChannelSnapshot(logTag, logContext);
            return sample;
        }

        /// <summary>对样本执行测高校验并写回 IsValid。</summary>
        public bool ApplyValidation(ProbeAngleSample sample, RecipeParameter recipe, int round)
        {
            if (sample == null)
                return false;

            var ok = ProbeSampleValidation.ValidateForMeasure(
                sample, recipe, round, out var reason, out _);
            sample.IsValid = ok;
            sample.ValidationReason = reason;
            if (!ok)
                Logs.LogWarning($"[SyncProbe] 校验未通过: {reason}");
            return ok;
        }

        /// <summary>兼容旧调用：四通道最大值（测厚请改用 ReadAngleSample）。</summary>
        public double ReadMaxChannelValue(string logTag = "四通道取max")
        {
            if (!_probeService.IsInitialized)
            {
                Logs.LogWarning("[SyncProbe] 探针未初始化，ReadMax 返回0");
                return 0;
            }

            double max = 0;
            int maxCh = -1;
            for (int i = 0; i < 4; i++)
            {
                var v = _probeService.GetCurrentValue(i);
                if (v > max)
                {
                    max = v;
                    maxCh = i;
                }
            }

            LogChannelSnapshot(logTag, $"maxCh={maxCh} max={max:F2}");
            return max;
        }
    }
}
