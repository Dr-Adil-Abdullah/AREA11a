using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Area11.Core.Models;

namespace Area11.Desktop.Converters;

/// <summary>
/// Maps selection to the same themed border used by the Stock directory. The boolean form is used
/// by ListBoxItem/DataGridRow; the multi-value form compares a product row/card with the view
/// model's SelectedProduct for controls such as POS overlay buttons.
/// </summary>
public sealed class ProductSelectionConverter : IValueConverter, IMultiValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var selected = value is bool flag && flag;
        return SelectionBrush(parameter as string, selected);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException("Product selection is one-way.");

    public object ConvertMulti(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var selected = values.Length >= 2 && SameProduct(values[0], values[1]);
        var mode = parameter as string;
        if (mode == "visibility") return selected ? Visibility.Visible : Visibility.Collapsed;
        return SelectionBrush(mode, selected);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException("Product selection is one-way.");

    private static bool SameProduct(object? row, object? selected)
    {
        if (row is Product product && selected is Product chosen)
            return product.Id > 0 && product.Id == chosen.Id;
        if (row is PhysicalAuditProductChoice auditRow && selected is PhysicalAuditProductChoice auditChosen)
            return auditRow.ProductId > 0 && auditRow.ProductId == auditChosen.ProductId;
        return false;
    }

    private static object SelectionBrush(string? mode, bool selected)
    {
        if (mode == "visibility") return selected ? Visibility.Visible : Visibility.Collapsed;
        var key = mode == "background"
            ? selected ? "BrandSoftBrush" : "Transparent"
            : mode == "card"
                ? selected ? "BrandSoftBrush" : "SurfaceBrush"
                : selected ? "BrandBrush" : "LineBrush";
        if (Application.Current?.TryFindResource(key) is Brush themed) return themed;
        if (mode == "background") return selected ? Brushes.LightYellow : Brushes.Transparent;
        if (mode == "card") return selected ? Brushes.LightYellow : Brushes.White;
        return selected ? Brushes.DarkOrange : Brushes.LightGray;
    }
}
