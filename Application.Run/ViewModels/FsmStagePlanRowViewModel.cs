using Application.Run.Operation.WorkFlow;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;

namespace Application.Run.ViewModels
{
    /// <summary>预分配弹窗单行：阶段详情、预估用时与当前进度箭头。</summary>
    public class FsmStagePlanRowViewModel : ReactiveObject
    {
        /// <summary>阶段标签，与 OperationStagePlan.Label 一致。</summary>
        public string Label { get; }

        /// <summary>位点/速度/ΔZ 详情列。</summary>
        [Reactive] public string DetailLine { get; set; }

        /// <summary>预估用时列。</summary>
        [Reactive] public string EstimateText { get; set; }

        /// <summary>是否为 FSM 当前 Wheel 阶段（显示红色箭头）。</summary>
        [Reactive] public bool IsCurrent { get; set; }

        public FsmStagePlanRowViewModel(OperationStagePlan plan)
        {
            Label = plan.Label;
            DetailLine = plan.DetailLine;
            EstimateText = plan.EstimateText;
        }
    }
}
