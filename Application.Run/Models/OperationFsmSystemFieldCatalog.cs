using System.Collections.Generic;

namespace Application.Run.Models
{
    /// <summary>Operation FSM 主流程弹窗：机床标定字段清单。</summary>
    public static class OperationFsmSystemFieldCatalog
    {
        public static IReadOnlyList<OperationFsmSystemFieldDescriptor> Fields { get; } =
            new List<OperationFsmSystemFieldDescriptor>
            {
                Field(OperationFsmSystemFieldKey.ZAxisTableTouchPosition, "Z轴触台面位置", "μm"),
                Field(OperationFsmSystemFieldKey.DressTouchPosition, "修刀触点(系统)", "μm"),
                Field(OperationFsmSystemFieldKey.DressWheelPosition, "修刀 Wheel 位", "μm"),
                Field(OperationFsmSystemFieldKey.DressTurnSpeed, "修刀磨刀石转速", "RPM(0=轴卡)")
            };

        private static OperationFsmSystemFieldDescriptor Field(
            OperationFsmSystemFieldKey key,
            string label,
            string unit)
        {
            return new OperationFsmSystemFieldDescriptor
            {
                Key = key,
                Label = label,
                Unit = unit
            };
        }
    }
}
