using Application.Run.Models;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;

namespace Application.Run.ViewModels
{
    /// <summary>主流程弹窗单行系统标定参数。</summary>
    public class OperationFsmSystemFieldRowViewModel : ReactiveObject
    {
        public OperationFsmSystemFieldDescriptor Descriptor { get; }

        [Reactive] public string Value { get; set; }
        [Reactive] public bool IsEditorReadOnly { get; set; }

        public string Label => Descriptor?.Label ?? string.Empty;
        public string Unit => Descriptor?.Unit ?? string.Empty;

        public OperationFsmSystemFieldRowViewModel(
            OperationFsmSystemFieldDescriptor descriptor,
            string value,
            bool isEditorReadOnly)
        {
            Descriptor = descriptor;
            Value = value ?? string.Empty;
            IsEditorReadOnly = isEditorReadOnly;
        }
    }
}
