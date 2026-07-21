using ReactiveUI;
using ReactiveUI.Fody.Helpers;

namespace Application.Main.ViewModels
{
    /// <summary>Grindler OPC 信号行：显示前缀、标签、当前值与配置状态。</summary>
    public class MachineIOPlcSignalItem : ReactiveObject
    {
        public int Index { get; set; }
        public string Name { get; set; }
        public string Label { get; set; }
        public bool IsOutput { get; set; }

        /// <summary>界面前缀，如 [PLC IN06]。</summary>
        public string Prefix { get; set; }

        [Reactive] public bool Value { get; set; }
        [Reactive] public bool IsConfigured { get; set; }
        [Reactive] public bool IsValid { get; set; }
        [Reactive] public string StatusText { get; set; }
    }
}
