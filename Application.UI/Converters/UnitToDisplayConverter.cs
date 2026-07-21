using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;

namespace Application.UI.Converters
{
    public class UnitToDisplayConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int unit)
            {
                // Type = 2 表示旋转轴，显示 rpm
                // 否则显示 um/s
                return unit == 2 ? "rpm" : "um/s";
            }
            return "um/s";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
