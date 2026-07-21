using Application.Run.Models;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;
using System.Collections.Generic;

namespace Application.Run.ViewModels
{
    /// <summary>主流程弹窗单行配方参数。</summary>
    public class OperationFsmRecipeFieldRowViewModel : ReactiveObject
    {
        public static IReadOnlyList<string> BooleanChoices { get; } = new[] { "True", "False" };

        public OperationFsmRecipeFieldDescriptor Descriptor { get; }

        [Reactive] public string Value { get; set; }

        public string Label => Descriptor?.Label ?? string.Empty;
        public string Unit => Descriptor?.Unit ?? string.Empty;
        public bool IsBoolean => Descriptor?.IsBoolean == true;

        public OperationFsmRecipeFieldRowViewModel(OperationFsmRecipeFieldDescriptor descriptor, string value)
        {
            Descriptor = descriptor;
            Value = value ?? string.Empty;
        }
    }
}
