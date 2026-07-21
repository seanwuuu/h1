namespace Application.Run.Models
{
    /// <summary>Operation 主流程弹窗：配方参数字段元数据。</summary>
    public sealed class OperationFsmRecipeFieldDescriptor
    {
        public string PropertyName { get; set; }
        public string Label { get; set; }
        public string Unit { get; set; }
        public bool IsBoolean { get; set; }
        public bool IsAdvanced { get; set; }
    }
}
