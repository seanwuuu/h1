using Application.Recipe.Models;
using System;

namespace Application.Run.Operation.Sync
{
    /// <summary>探针四通道与片厚合理性校验（测高 FSM 与 SyncProbe 共用）。</summary>
    public static class ProbeSampleValidation
    {
        /// <summary>单通道 / 片厚绝对上限（μm）。</summary>
        public const double MaxPlausibleChannelUm = 50000;

        public const double MaxPlausibleThickUm = 50000;

        /// <summary>台厚(CH3) 归档下限（μm）；低于此值视为归零差分基准，可不记台厚样本。</summary>
        public const double MinTableThickArchiveUm = 10;

        /// <summary>配方已配置 OriginThick 上下限时使用；否则仅校验正数与绝对上限。</summary>
        public static bool HasConfiguredThickLimits(RecipeParameter recipe)
        {
            return recipe != null
                   && recipe.OriginThickMinLimit > 0
                   && recipe.OriginThickMaxLimit > recipe.OriginThickMinLimit;
        }

        /// <summary>通道读数是否在物理合理域内。</summary>
        public static bool IsPlausibleChannel(double value)
        {
            return !double.IsNaN(value) && value > 0 && value <= MaxPlausibleChannelUm;
        }

        /// <summary>片厚合理：正数且不超过绝对上限；仅当配方配置了限值时才做 Origin 带宽校验。</summary>
        public static bool IsPlausibleThick(double thick, RecipeParameter recipe)
        {
            if (double.IsNaN(thick) || thick <= 0 || thick > MaxPlausibleThickUm)
                return false;

            if (!HasConfiguredThickLimits(recipe))
                return true;

            return thick >= recipe.OriginThickMinLimit && thick <= recipe.OriginThickMaxLimit;
        }

        /// <summary>获取片厚允许范围（μm）；未配置限值时返回宽松绝对域。</summary>
        public static (double min, double max) GetThicknessBounds(RecipeParameter recipe)
        {
            if (HasConfiguredThickLimits(recipe))
                return (recipe.OriginThickMinLimit, recipe.OriginThickMaxLimit);

            return (0, MaxPlausibleThickUm);
        }

        /// <summary>三片厚均为正且通道3低于通道0~2。</summary>
        public static bool HasPositiveThicknessRelation(ProbeAngleSample sample)
        {
            if (sample == null)
                return false;

            return sample.Thick1 > 0 && sample.Thick2 > 0 && sample.Thick3 > 0
                   && sample.Ch4 < sample.Ch1 && sample.Ch4 < sample.Ch2 && sample.Ch4 < sample.Ch3;
        }

        /// <summary>校验四通道原始值。</summary>
        public static bool ValidateChannels(ProbeAngleSample sample, out string reason)
        {
            reason = null;
            if (sample == null)
            {
                reason = "采样为空";
                return false;
            }

            if (!IsPlausibleChannel(sample.Ch1))
            {
                reason = $"通道0 异常={sample.Ch1:F2}";
                return false;
            }

            if (!IsPlausibleChannel(sample.Ch2))
            {
                reason = $"通道1 异常={sample.Ch2:F2}";
                return false;
            }

            if (!IsPlausibleChannel(sample.Ch3))
            {
                reason = $"通道2 异常={sample.Ch3:F2}";
                return false;
            }

            if (!IsPlausibleChannel(sample.Ch4))
            {
                reason = $"通道3 异常={sample.Ch4:F2}";
                return false;
            }

            return true;
        }

        /// <summary>测高归档前完整校验；Round1 要求三片厚均为正且通过合理域。</summary>
        public static bool ValidateForMeasure(
            ProbeAngleSample sample,
            RecipeParameter recipe,
            int round,
            out string reason,
            out int validThickCount)
        {
            reason = null;
            validThickCount = 0;

            if (!ValidateChannels(sample, out reason))
                return false;

            if (!HasPositiveThicknessRelation(sample))
            {
                reason = sample.Ch4 > sample.Ch1 && sample.Ch4 > sample.Ch2 && sample.Ch4 > sample.Ch3
                    ? "通道3大于通道0~2"
                    : "片厚未全为正";
                return false;
            }

            var bounds = GetThicknessBounds(recipe);
            var thicks = new[] { sample.Thick1, sample.Thick2, sample.Thick3 };

            for (int i = 0; i < thicks.Length; i++)
            {
                if (IsPlausibleThick(thicks[i], recipe))
                    validThickCount++;
            }

            if (round == 1 && validThickCount < 3)
            {
                if (HasConfiguredThickLimits(recipe))
                    reason = $"Round1 需 3/3 有效片厚，当前={validThickCount}/3（允许范围 {bounds.min:F0}~{bounds.max:F0} μm）";
                else
                    reason = $"Round1 需 3/3 有效片厚，当前={validThickCount}/3（绝对上限 {MaxPlausibleThickUm:F0} μm）";
                return false;
            }

            if (validThickCount == 0)
            {
                reason = "无有效片厚";
                return false;
            }

            return true;
        }

        /// <summary>稳定采样：三片厚为正、通道合理，且与上次片厚波动在容差内。</summary>
        public static bool IsStableCandidate(
            ProbeAngleSample sample,
            RecipeParameter recipe,
            ProbeAngleSample previous,
            double toleranceUm,
            out string reason)
        {
            reason = null;
            if (!TryAcceptTimeoutFallback(sample, recipe, out reason))
                return false;

            if (previous != null)
            {
                if (Math.Abs(sample.Thick1 - previous.Thick1) > toleranceUm
                    || Math.Abs(sample.Thick2 - previous.Thick2) > toleranceUm
                    || Math.Abs(sample.Thick3 - previous.Thick3) > toleranceUm)
                {
                    reason = "片厚波动超容差";
                    return false;
                }
            }

            reason = null;
            return true;
        }

        /// <summary>生成采样被拒说明（稳定超时 / FailChain 日志用）。</summary>
        public static string DescribeSampleRejection(ProbeAngleSample sample, RecipeParameter recipe)
        {
            if (sample == null)
                return "采样为空";

            if (!ValidateChannels(sample, out var chReason))
                return chReason;

            if (!HasPositiveThicknessRelation(sample))
            {
                if (sample.Ch4 > sample.Ch1 && sample.Ch4 > sample.Ch2 && sample.Ch4 > sample.Ch3)
                    return $"通道3({sample.Ch4:F2})大于通道0~2({sample.Ch1:F2}/{sample.Ch2:F2}/{sample.Ch3:F2})，需通道0~2>通道3";

                return $"片厚未全为正(片厚0={sample.Thick1:F2} 片厚1={sample.Thick2:F2} 片厚2={sample.Thick3:F2})";
            }

            if (!IsPlausibleThick(sample.Thick1, recipe))
                return $"片厚0={sample.Thick1:F2} 超出合理域";
            if (!IsPlausibleThick(sample.Thick2, recipe))
                return $"片厚1={sample.Thick2:F2} 超出合理域";
            if (!IsPlausibleThick(sample.Thick3, recipe))
                return $"片厚2={sample.Thick3:F2} 超出合理域";

            return "校验未通过";
        }

        /// <summary>超时兜底：最后一帧四通道合理且三片厚均为正（不要求 Origin 带宽）。</summary>
        public static bool TryAcceptTimeoutFallback(
            ProbeAngleSample sample,
            RecipeParameter recipe,
            out string reason)
        {
            reason = null;
            if (!ValidateChannels(sample, out reason))
                return false;

            if (!HasPositiveThicknessRelation(sample))
            {
                reason = "片厚未全为正或通道3不小于通道0~2";
                return false;
            }

            if (!IsPlausibleThick(sample.Thick1, recipe)
                || !IsPlausibleThick(sample.Thick2, recipe)
                || !IsPlausibleThick(sample.Thick3, recipe))
            {
                reason = "片厚超出合理域";
                return false;
            }

            reason = $"片厚0={sample.Thick1:F2} 片厚1={sample.Thick2:F2} 片厚2={sample.Thick3:F2}";
            return true;
        }
    }
}
