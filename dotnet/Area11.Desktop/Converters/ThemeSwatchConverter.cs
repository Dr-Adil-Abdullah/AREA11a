using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Area11.Core.Utils;

namespace Area11.Desktop.Converters;

/// <summary>
/// The fixed preview chip for one appearance choice: the accent colour of that theme (light brand
/// hex, which is constant for both modes). Deliberately independent of the CURRENT theme, so the
/// swatches always show what each choice looks like.
/// </summary>
public sealed class ThemeSwatchConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var key = value as string ?? string.Empty;
        var variant = AppThemes.Find(key) ?? AppThemes.Default;
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(variant.Colors.Brand);
            return new SolidColorBrush(color);
        }
        catch (FormatException)
        {
            return new SolidColorBrush(Colors.Gray);
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException("A theme swatch is not an input.");
}
