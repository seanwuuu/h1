using System.Collections.Generic;
using System.Linq;

namespace Application.Run.Models
{
    /// <summary>FSM 跑前可编辑配方字段清单（按通用/一磨/二磨/三磨/修刀分段）。</summary>
    public static class OperationFsmRecipeFieldCatalog
    {
        public static IReadOnlyList<OperationFsmRecipeFieldDescriptor> CommonFields { get; } =
            new List<OperationFsmRecipeFieldDescriptor>
            {
                Field("TotalGrindAmount", "总磨削量", "μm"),
                Field("RapidMoveSpeed", "快移速度", "μm/s"),
                Field("RapidSafetyGap", "快移安全余量", "μm"),
                Field("EscapeCutDis", "退刀量", "μm"),
                Field("EscapeCutSpeed", "退刀速度", "μm/s"),
            };

        public static IReadOnlyList<OperationFsmRecipeFieldDescriptor> Grind1Fields { get; } =
            new List<OperationFsmRecipeFieldDescriptor>
            {
                Field("FirstSafetyGapSpeed", "一磨安全速度", "μm/s"),
                Field("FirstWheelSpeed", "一磨砂轮转速", "RPM"),
                Field("FirstTableSpeed", "一磨工作台转速", "RPM"),
                Field("FirstFeedSpeed", "一磨进给速度", "μm/s"),
                Field("FirstSparkOut", "一磨光整时间", "秒"),
            };

        public static IReadOnlyList<OperationFsmRecipeFieldDescriptor> Grind2Fields { get; } =
            new List<OperationFsmRecipeFieldDescriptor>
            {
                Field("SecondWorkWear", "二磨预留去除量", "μm"),
                Field("SecondSafetyGap", "二磨安全余量", "μm"),
                Field("SecondSafetyGapSpeed", "二磨安全速度", "μm/s"),
                Field("SecondWheelSpeed", "二磨砂轮转速", "RPM"),
                Field("SecondTableSpeed", "二磨工作台转速", "RPM"),
                Field("SecondFeedSpeed", "二磨进给速度", "μm/s"),
                Field("SecondSparkOut", "二磨光整时间", "秒"),
                BoolField("AutoDress2ndGrindUse", "二磨后自动修刀"),
            };

        public static IReadOnlyList<OperationFsmRecipeFieldDescriptor> Grind3Fields { get; } =
            new List<OperationFsmRecipeFieldDescriptor>
            {
                Field("ThirdWorkWear", "三磨预留去除量", "μm"),
                Field("ThirdSafetyGap", "三磨安全余量", "μm"),
                Field("ThirdSafetyGapSpeed", "三磨安全速度", "μm/s"),
                Field("ThirdWheelSpeed", "三磨砂轮转速", "RPM"),
                Field("ThirdTableSpeed", "三磨工作台转速", "RPM"),
                Field("ThirdFeedSpeed", "三磨进给速度", "μm/s"),
                Field("ThirdSparkOut", "三磨光整时间", "秒"),
                BoolField("AutoDress3rdGrindUse", "三磨后自动修刀"),
            };

        public static IReadOnlyList<OperationFsmRecipeFieldDescriptor> DressFields { get; } =
            new List<OperationFsmRecipeFieldDescriptor>
            {
                Field("AutoDressWheelSpeed", "修刀砂轮转速", "RPM"),
                Field("AutoDressDressSpeed", "修刀安全速度", "μm/s"),
                Field("AutoDressDressWear", "修刀进给量", "μm"),
                Field("AutoDressSafetyGap", "修刀安全余量", "μm"),
                Field("AutoDress2ndFeedSpeed", "修刀慢速进给", "μm/s"),
                Field("DressTouchPositionPersist", "修刀触点记录", "μm(0=系统)"),
            };

        /// <summary>全部主配方字段（校验/存储遍历用）。</summary>
        public static IReadOnlyList<OperationFsmRecipeFieldDescriptor> MainFields { get; } =
            CommonFields
                .Concat(Grind1Fields)
                .Concat(Grind2Fields)
                .Concat(Grind3Fields)
                .Concat(DressFields)
                .ToList();

        public static IReadOnlyList<OperationFsmRecipeFieldDescriptor> AdvancedFields { get; } =
            new List<OperationFsmRecipeFieldDescriptor>
            {
                Field("WheelWearMaxLimit", "砂轮累计磨损上限", "μm", advanced: true),
                Field("Wear2MaxLimit", "Wear2 及格上限", "μm", advanced: true),
                Field("Wear3MaxLimit", "Wear3 及格上限", "μm", advanced: true),
                Field("Wear4MaxLimit", "Wear4 及格上限", "μm", advanced: true),
                Field("GrindRetryMax", "每段重磨次数", "", advanced: true),
            };

        private static OperationFsmRecipeFieldDescriptor Field(
            string name,
            string label,
            string unit,
            bool advanced = false)
        {
            return new OperationFsmRecipeFieldDescriptor
            {
                PropertyName = name,
                Label = label,
                Unit = unit,
                IsAdvanced = advanced
            };
        }

        private static OperationFsmRecipeFieldDescriptor BoolField(string name, string label, bool advanced = false)
        {
            return new OperationFsmRecipeFieldDescriptor
            {
                PropertyName = name,
                Label = label,
                Unit = string.Empty,
                IsBoolean = true,
                IsAdvanced = advanced
            };
        }
    }
}
