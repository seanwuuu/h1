
using System;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;

namespace Application.Run.SelfGrind.Views
{
    public partial class SelfGrindDebugView : UserControl
    {
        public SelfGrindDebugView()
        {
            InitializeComponent();
        }
    }

    public class ProgressFillWidthConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Length < 2)
            {
                return 0d;
            }

            var width = values[0] is double w ? w : 0d;
            var percent = values[1] is double p ? p : 0d;
            if (percent < 0)
            {
                percent = 0;
            }

            if (percent > 100)
            {
                percent = 100;
            }

            return width * percent / 100d;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}

