using System.Globalization;
using System.Windows.Data;

namespace ElRacoonAI.Converters;

/// <summary>
/// MultiBinding converter — retourne true si les deux valeurs sont égales.
/// Utilisé pour détecter le profil actif dans la barre des profils.
/// </summary>
public class EqualObjectConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length != 2) return false;
        return values[0]?.ToString() == values[1]?.ToString();
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
