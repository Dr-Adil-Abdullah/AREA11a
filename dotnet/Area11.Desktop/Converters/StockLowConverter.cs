using System.Globalization;
using System.Windows.Data;

namespace Area11.Desktop.Converters;

/// <summary>
/// True when a product row should shout about its shelf level (at or below its reorder level).
/// A reorder level of zero means the owner does not track that product, so it is never "low".
/// </summary>
public sealed class StockLowConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Area11.Core.Models.Product product
            && product.ReorderLevel > 0
            && product.StockBase <= product.ReorderLevel;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
