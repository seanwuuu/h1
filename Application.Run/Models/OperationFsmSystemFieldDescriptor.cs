namespace Application.Run.Models
{
    /// <summary>主流程弹窗：系统标定字段元数据。</summary>
    public sealed class OperationFsmSystemFieldDescriptor
    {
        public OperationFsmSystemFieldKey Key { get; set; }
        public string Label { get; set; }
        public string Unit { get; set; }
    }
}
