using System.Globalization;

namespace Area11.Core.Models;

/// <summary>One app-wide rule for automatically generated physical location names.</summary>
public static class PhysicalAuditLocationLabels
{
    public const string ColumnFirst = "column-first";
    public const string RowFirst = "row-first";
    public const string SettingKey = "audit.locationNameOrder";

    public static string NormalizeOrder(string? value) =>
        string.Equals(value?.Trim(), RowFirst, StringComparison.OrdinalIgnoreCase) ? RowFirst : ColumnFirst;

    public static bool IsValidOrder(string? value) =>
        string.Equals(value?.Trim(), ColumnFirst, StringComparison.OrdinalIgnoreCase)
        || string.Equals(value?.Trim(), RowFirst, StringComparison.OrdinalIgnoreCase);

    /// <summary>Numeric coordinates remain stable; an owner name replaces only the display token.</summary>
    public static string DimensionName(int number, string? customName) =>
        string.IsNullOrWhiteSpace(customName)
            ? number.ToString(CultureInfo.InvariantCulture)
            : customName.Trim();

    /// <summary>
    /// Builds the automatic label. Column-first produces A-3 / CA-11; row-first produces 3-A / 11-CA.
    /// A custom bin name is the complete label until Clear to Auto stores NULL and calls this again.
    /// </summary>
    public static string Build(
        int rowNumber,
        int columnNumber,
        string? rowName = null,
        string? columnName = null,
        string? binName = null,
        string? order = null)
    {
        if (!string.IsNullOrWhiteSpace(binName)) return binName.Trim();
        var row = DimensionName(rowNumber, rowName);
        var column = DimensionName(columnNumber, columnName);
        return NormalizeOrder(order) == RowFirst
            ? row + "-" + column
            : column + "-" + row;
    }

    public static string FullLabel(string cabinetName, string locationLabel) =>
        (string.IsNullOrWhiteSpace(cabinetName) ? "Cabinet" : cabinetName.Trim())
        + " > " + locationLabel;

    /// <summary>Legacy text is used only for old snapshots and compatibility-created objects.</summary>
    public static string Legacy(int rowNumber, int columnNumber) =>
        "Column " + columnNumber.ToString(CultureInfo.InvariantCulture)
        + ", Row " + rowNumber.ToString(CultureInfo.InvariantCulture);
}
