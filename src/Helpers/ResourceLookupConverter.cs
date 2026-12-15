using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Pigsty.Helpers
{
    public class ResourceLookupConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string key = value as string;
            if (string.IsNullOrEmpty(key) || Application.Current == null)
            {
                return null;
            }
            return Application.Current.TryFindResource(key);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
