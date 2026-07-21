using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;

namespace Application.UI.Converters
{
    public class ValueFormatConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null) return "";

            // 根据实际类型格式化
            if (value is float floatValue)
                return floatValue.ToString("F3");
            if (value is double doubleValue)
                return doubleValue.ToString("F3");
            if (value is int intValue)
                return intValue.ToString();
            if (value is short shortValue)
                return shortValue.ToString();
            if (value is ushort ushortValue)
                return ushortValue.ToString();
            if (value is uint uintValue)
                return uintValue.ToString();
            if (value is bool boolValue)
                return boolValue ? "True" : "False";

            return value.ToString();
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
