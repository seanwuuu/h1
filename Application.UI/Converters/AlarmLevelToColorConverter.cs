using Core.Enum;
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
    public class AlarmLevelToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is AlarmLevel level)
            {
                switch (level)
                {
                    case AlarmLevel.Critical:
                        return Brushes.DarkRed;
                    case AlarmLevel.Error:
                        return Brushes.Red;
                    case AlarmLevel.Warning:
                        return Brushes.Goldenrod;
                    case AlarmLevel.Info:
                        return Brushes.Gray;
                    default:
                        return Brushes.Black;
                }
            }
            return Brushes.Black;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
