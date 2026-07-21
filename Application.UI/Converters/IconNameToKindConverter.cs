using MahApps.Metro.IconPacks;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;

namespace Application.UI.Converters
{
    public class IconNameToKindConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string iconName)
            {
                switch (iconName)
                {
                    case "Folder": return PackIconMaterialKind.Folder;
                    case "FileDocument": return PackIconMaterialKind.FileDocument;
                    default: return PackIconMaterialKind.HelpCircle;
                }
            }
            return PackIconMaterialKind.HelpCircle;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
