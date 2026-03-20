using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ElRacoonAI.Converters;

/// <summary>
/// Convertit un bool en Visibility inversé.
/// True → Collapsed, False → Visible
/// Utilisé pour masquer le titre quand IsRenaming = true.
/// </summary>
public class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
