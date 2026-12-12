using System.Globalization;

namespace Area11.Core.Models;

/// <summary>
/// Canonical identities for product-level alert items. Generic Stock and expiry identities use
/// separate builders so expired and near-expiry conditions cannot enter the generic Stock namespace.
/// </summary>
public static class AlertIdentityKeys
{
    // Expiry states have their own namespace and must never be routed through StockProduct.
    private static readonly HashSet<string> ProductStockTypes = new(StringComparer.Ordinal)
    {
        "negstock", "quarantine", "lowstock", "supplier_cutoff", "stock_mismatch"
    };

    /// <summary>Former shared expiry-family namespace, retained only to identify old local keys.</summary>
    public const string ExpiryFamily = "expiry";

    /// <summary>
    /// Builds the stable identity for one non-expiry product-level Stock alert type. Supplier cutoff
    /// inserts an explicit product segment so its key cannot collide with legacy batch history.
    /// Expired and near-expiry types are rejected here and must use <see cref="ExpiryProduct"/>.
    /// </summary>
    public static string StockProduct(string type, int productId)
    {
        var cleanType = NormalizeType(type);
        RequirePositiveProductId(productId);
        if (!ProductStockTypes.Contains(cleanType))
        {
            throw new ArgumentException("That alert type has no approved generic Stock identity.", nameof(type));
        }

        return FormatProductIdentity(cleanType, productId);
    }

    /// <summary>
    /// Builds one dedicated expiry identity. Expired and near-expiry items deliberately keep their
    /// own type namespace, even when they belong to the same product; this never calls StockProduct.
    /// </summary>
    public static string ExpiryProduct(string type, int productId)
    {
        if (type is not ("expired" or "expiry_soon"))
        {
            throw new ArgumentException("Expiry identities must use the expired or expiry_soon type.", nameof(type));
        }

        RequirePositiveProductId(productId);
        return FormatProductIdentity(type, productId);
    }

    /// <summary>Formats the former product-family key for legacy local-state compatibility only.</summary>
    public static string LegacyExpiryFamilyProduct(int productId)
    {
        RequirePositiveProductId(productId);
        return ExpiryFamily + ":" + productId.ToString(CultureInfo.InvariantCulture);
    }

    private static void RequirePositiveProductId(int productId)
    {
        if (productId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(productId), "A product identity must be positive.");
        }
    }

    private static string FormatProductIdentity(string cleanType, int productId)
    {
        var prefix = cleanType == "supplier_cutoff" ? "supplier_cutoff:product:" : cleanType + ":";
        return prefix + productId.ToString(CultureInfo.InvariantCulture);
    }

    private static string NormalizeType(string type)
    {
        if (string.IsNullOrWhiteSpace(type) || !string.Equals(type, type.Trim(), StringComparison.Ordinal))
        {
            throw new ArgumentException("An alert type must be a non-empty canonical key.", nameof(type));
        }

        if (type.Length > 64 || type[0] < 'a' || type[0] > 'z'
            || type.Any(character => !((character >= 'a' && character <= 'z')
                || (character >= '0' && character <= '9') || character == '_')))
        {
            throw new ArgumentException("An alert type key must use lowercase letters, digits and underscores.", nameof(type));
        }

        return type;
    }
}
