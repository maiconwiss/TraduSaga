using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Data;

namespace TraduSaga.MVVM.Common
{
    public sealed class NativeCultureNameConverter : IValueConverter
    {
        private static readonly IReadOnlyDictionary<string, string> NativeNames = new Dictionary<string, string>
        {
            ["en-US"] = "English",
            ["pt-BR"] = "Português",
            ["ru-RU"] = "Русский",
            ["zh-CN"] = "中文",
            ["es-ES"] = "Español"
        };

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is CultureInfo cultureInfo && NativeNames.TryGetValue(cultureInfo.Name, out var nativeName))
            {
                return nativeName;
            }

            return value?.ToString() ?? string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
