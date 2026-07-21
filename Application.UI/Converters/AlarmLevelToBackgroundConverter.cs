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
    public class AlarmLevelToBackgroundConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is AlarmLevel level)
            {
                switch (level)
                {
                    case AlarmLevel.Critical:
                        return Brushes.Red;
                    case AlarmLevel.Error:
                        return Brushes.Yellow;
                    case AlarmLevel.Warning:
                        return new SolidColorBrush(Color.FromRgb(255, 250, 220));
                    case AlarmLevel.Info:
                        return Brushes.White;
                    default:
                        return Brushes.White;
                }
            }
            return Brushes.White;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
