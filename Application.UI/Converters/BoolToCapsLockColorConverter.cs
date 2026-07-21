using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Media;

namespace Application.UI.Converters
{
    public class BoolToCapsLockColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isCaps = value is bool && (bool)value;
            return isCaps ? new SolidColorBrush(Color.FromRgb(0xFF, 0xCC, 0x00)) : new SolidColorBrush(Color.FromRgb(0xD9, 0xE8, 0xF5));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
