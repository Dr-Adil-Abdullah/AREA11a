using System.Globalization;
using System.Windows.Data;

namespace Area11.Desktop.Converters;

public sealed class CardMarginConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values is [int id, IReadOnlyDictionary<int, double> margins] && margins.TryGetValue(id, out var margin)
            ? $"Margin {margin:0.#}%" : string.Empty;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
