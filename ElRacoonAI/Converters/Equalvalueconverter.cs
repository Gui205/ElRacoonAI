using System.Globalization;
using System.Windows.Data;

namespace ElRacoonAI.Converters;

public class EqualValueConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int intVal && parameter is string param
            && int.TryParse(param, out var target))
            return intVal == target;
        return false;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is true && parameter is string param
            && int.TryParse(param, out var target))
            return target;
        return Binding.DoNothing;
    }
}