using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;

namespace Application.UI.Converters
{
    public class CapsLockTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (parameter is string letter && letter.Length == 1 && char.IsLetter(letter[0]))
            {
                bool isCaps = value is bool && (bool)value;
                return isCaps ? letter.ToUpper() : letter.ToLower();
            }
            return parameter;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
