using Application.Recipe.Models;
using Application.Run.Models;
using System;
using System.Globalization;
using System.Reflection;

namespace Application.Run.Services
{
    /// <summary>配方参数与 UI 字符串互转。</summary>
    public static class OperationFsmRecipeParameterMapper
    {
        public static string ReadField(RecipeParameter parameters, OperationFsmRecipeFieldDescriptor descriptor)
        {
            if (parameters == null || descriptor == null)
                return string.Empty;

            var value = GetPropertyValue(parameters, descriptor.PropertyName);
            if (value == null)
                return string.Empty;

            if (descriptor.IsBoolean)
                return (bool)value ? "True" : "False";

            if (value is int intVal)
                return intVal.ToString(CultureInfo.InvariantCulture);

            if (value is double doubleVal)
                return doubleVal.ToString("G", CultureInfo.InvariantCulture);

            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        public static bool TryWriteField(
            RecipeParameter parameters,
            OperationFsmRecipeFieldDescriptor descriptor,
            string text,
            out string error)
        {
            error = null;
            if (parameters == null || descriptor == null)
            {
                error = "参数为空";
                return false;
            }

            var property = typeof(RecipeParameter).GetProperty(
                descriptor.PropertyName,
                BindingFlags.Instance | BindingFlags.Public);
            if (property == null)
            {
                error = $"未知字段 {descriptor.PropertyName}";
                return false;
            }

            try
            {
                if (descriptor.IsBoolean)
                {
                    var trimmed = text?.Trim() ?? string.Empty;
                    bool boolVal;
                    if (bool.TryParse(trimmed, out boolVal))
                    {
                        property.SetValue(parameters, boolVal);
                        return true;
                    }

                    if (trimmed == "1" || string.Equals(trimmed, "是", StringComparison.OrdinalIgnoreCase))
                    {
                        property.SetValue(parameters, true);
                        return true;
                    }

                    if (trimmed == "0" || string.Equals(trimmed, "否", StringComparison.OrdinalIgnoreCase))
                    {
                        property.SetValue(parameters, false);
                        return true;
                    }

                    error = $"{descriptor.Label} 须为 True/False";
                    return false;
                }

                if (property.PropertyType == typeof(int))
                {
                    if (!int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var intVal))
                    {
                        error = $"{descriptor.Label} 须为整数";
                        return false;
                    }

                    property.SetValue(parameters, intVal);
                    return true;
                }

                if (!double.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleVal))
                {
                    error = $"{descriptor.Label} 须为数字";
                    return false;
                }

                property.SetValue(parameters, doubleVal);
                return true;
            }
            catch (Exception ex)
            {
                error = $"{descriptor.Label} 写入失败: {ex.Message}";
                return false;
            }
        }

        private static object GetPropertyValue(RecipeParameter parameters, string propertyName)
        {
            return typeof(RecipeParameter).GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public)?.GetValue(parameters);
        }
    }
}
