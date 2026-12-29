using Area11.Core.Models;
using Area11.Core.Utils;
using Dapper;
using System.Globalization;

namespace Area11.Core.Services;

/// <summary>
/// Stock's directory projection: the ordinary catalog search first, then independent filters and
/// the chosen sort. Counter and Purchase searches keep their existing active-only behavior.
/// </summary>
public sealed partial class ProductService
{
    private const double CatalogDirectoryTolerance = 0.0005d;

    private sealed class CatalogDirectoryMetadataRow
    {
        public int Id { get; set; }
        public string? CreatedAt { get; set; }
        public string? NearestExpiryDate { get; set; }
        public string? LastSoldDate { get; set; }
        public string? LastPurchaseDate { get; set; }
        public bool HasNearExpiry { get; set; }
        public bool HasExpired { get; set; }
        public double GrossSoldBase { get; set; }
        public double ReturnedBase { get; set; }
    }

    private const string CatalogDirectoryEffectiveExpirySql =
        "COALESCE(NULLIF(TRIM(b.expiry_date), ''), date(b.expiry_ym || '-01', '+1 month', '-1 day'))";

    /// <summary>
    /// All Products is the active catalog; Closed Products is the explicit closed-history view.
    /// Lifecycle changes remain owner-only in SetProductActive; reading history does not reopen
    /// a product or reactivate any of its batches or locations.
    /// </summary>
    public ServiceResult<ProductSearchResult> CatalogDirectory(
        User? user,
        string? term = null,
        int? categoryId = null,
        int? companyId = null,
        bool lowStockOnly = false,
        string? strength = null,
        int? supplierId = null,
        ProductCatalogFilter filter = ProductCatalogFilter.AllProducts,
        ProductSortField sortField = ProductSortField.Name,
        ProductSortDirection direction = ProductSortDirection.Ascending,
        DateTime? asOfDate = null)
    {
        try
        {
            var result = SearchSmart(user, term, categoryId, companyId, lowStockOnly, strength,
                supplierId, ProductReadPurpose.Catalog, closedOnly: filter == ProductCatalogFilter.ClosedProducts);
            if (!result.Ok || result.Value is null)
                return ServiceResult<ProductSearchResult>.Fail(result.Error ?? "The product list could not be loaded.");

            var answer = result.Value;
            var today = (asOfDate ?? TimeSource.Now).Date;
            var settings = _settings ?? new SettingsService(_db, _audit, _log, _permissions);
            var levels = settings.ExpiryBands;
            var nearExpiry = today.AddDays(Math.Max(1, levels.Level3Days));
            EnrichCatalogDirectoryMetadata(answer.Items, today, nearExpiry);

            foreach (var product in answer.Items)
            {
                // DecorateProductLocations has already projected current, active cabinet/bin rows.
                // Thus an inactive bin or batch cannot be mistaken for a current assignment.
                product.HasUnassignedLocation = product.Active
                    && product.StockBase > CatalogDirectoryTolerance
                    && product.UnassignedStockBase > CatalogDirectoryTolerance;
            }

            var filtered = answer.Items.Where(product => MatchesCatalogDirectoryFilter(product, filter)).ToList();
            answer.Items.Clear();
            answer.Items.AddRange(SortCatalogDirectory(filtered, sortField, direction));
            return ServiceResult<ProductSearchResult>.Success(answer);
        }
        catch (ValidationException exception) { return ServiceResult<ProductSearchResult>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The product catalogue directory could not be loaded.", exception);
            return ServiceResult<ProductSearchResult>.Fail("The product list could not be loaded.");
        }
    }

    private void EnrichCatalogDirectoryMetadata(List<Product> products, DateTime today, DateTime nearExpiry)
    {
        if (products.Count == 0) return;
        var ids = System.Text.Json.JsonSerializer.Serialize(products.Select(product => product.Id).Distinct().ToArray());
        _db.Snapshot(connection =>
        {
            var rows = _db.Query<CatalogDirectoryMetadataRow>(connection, @"
SELECT p.id AS Id,
       p.created_at AS CreatedAt,
       (SELECT MIN(" + CatalogDirectoryEffectiveExpirySql + @")
        FROM batches b
        WHERE b.product_id=p.id AND b.active=1 AND b.qty_base > 0
          AND julianday(" + CatalogDirectoryEffectiveExpirySql + @") IS NOT NULL) AS NearestExpiryDate,
       (SELECT MAX(s.date) FROM sale_items si JOIN sales s ON s.id=si.sale_id
        WHERE si.product_id=p.id AND si.qty_base > 0
          AND s.status IN ('paid','partial','credit')) AS LastSoldDate,
       (SELECT MAX(pr.date)
        FROM purchase_items pi
        JOIN purchases pr ON pr.id=pi.purchase_id
        JOIN batches pb ON pb.id=pi.batch_id
        WHERE pi.product_id=p.id AND pi.qty_base > 0
          AND pb.is_sample=0
          AND COALESCE(LOWER(TRIM(pr.status)), '') NOT IN ('void','voided')) AS LastPurchaseDate,
       EXISTS(SELECT 1 FROM batches b
              WHERE b.product_id=p.id AND b.active=1 AND b.qty_base > 0
                AND julianday(" + CatalogDirectoryEffectiveExpirySql + @") BETWEEN julianday(@today) AND julianday(@nearExpiry)) AS HasNearExpiry,
       EXISTS(SELECT 1 FROM batches b
              WHERE b.product_id=p.id AND b.active=1 AND b.qty_base > 0
                AND julianday(" + CatalogDirectoryEffectiveExpirySql + @") < julianday(@today)) AS HasExpired,
       (SELECT CAST(COALESCE(SUM(si.qty_base),0) AS REAL) FROM sale_items si JOIN sales s ON s.id=si.sale_id
        WHERE si.product_id=p.id AND si.qty_base > 0
          AND s.status IN ('paid','partial','credit')) AS GrossSoldBase,
       (SELECT CAST(COALESCE(SUM(r.qty_base),0) AS REAL) FROM sale_returns r JOIN sales rs ON rs.id=r.sale_id
        WHERE r.product_id=p.id AND r.qty_base > 0
          AND rs.status IN ('paid','partial','credit')) AS ReturnedBase
FROM products p
WHERE p.id IN (SELECT value FROM json_each(@ids));",
                new { ids, today = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    nearExpiry = nearExpiry.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });
            var byId = rows.ToDictionary(row => row.Id);
            foreach (var product in products)
            {
                if (!byId.TryGetValue(product.Id, out var row)) continue;
                product.CreatedAt = row.CreatedAt;
                product.NearestExpiryDate = row.NearestExpiryDate;
                product.LastSoldDate = row.LastSoldDate;
                product.LastPurchaseDate = row.LastPurchaseDate;
                product.HasNearExpiry = row.HasNearExpiry;
                product.HasExpired = row.HasExpired;
                // Net means the actual valid-sale quantity minus valid returns. Do not clamp a
                // historical excess return to zero and hide the discrepancy from the owner.
                product.TotalSoldBase = row.GrossSoldBase - row.ReturnedBase;
            }
            return true;
        });
    }

    private static bool MatchesCatalogDirectoryFilter(Product product, ProductCatalogFilter filter)
    {
        const double tolerance = CatalogDirectoryTolerance;
        return filter switch
        {
            ProductCatalogFilter.AllProducts => true,
            ProductCatalogFilter.InStock => product.Active && product.StockBase > tolerance,
            ProductCatalogFilter.OutOfStock => product.Active && product.StockBase <= tolerance,
            // Match the existing low-stock alert: zero is low stock, negative historical stock
            // stays with the separate negative-stock guard. Out of Stock may therefore overlap.
            ProductCatalogFilter.LowStock => product.Active && product.StockBase >= 0
                && product.StockBase <= product.ReorderLevel + tolerance,
            ProductCatalogFilter.NearExpiry => product.Active && product.HasNearExpiry,
            ProductCatalogFilter.Expired => product.Active && product.HasExpired,
            ProductCatalogFilter.UnassignedLocation => product.Active && product.HasUnassignedLocation,
            ProductCatalogFilter.NeverSold => product.Active && string.IsNullOrWhiteSpace(product.LastSoldDate),
            ProductCatalogFilter.ClosedProducts => !product.Active,
            _ => true
        };
    }

    private static IOrderedEnumerable<Product> SortCatalogDirectory(
        IEnumerable<Product> source, ProductSortField field, ProductSortDirection direction)
    {
        var items = source.ToList();
        var ascending = direction == ProductSortDirection.Ascending;
        IOrderedEnumerable<Product> ordered;
        switch (field)
        {
            case ProductSortField.Name:
                ordered = ascending
                    ? items.OrderBy(product => product.Name, StringComparer.OrdinalIgnoreCase)
                    : items.OrderByDescending(product => product.Name, StringComparer.OrdinalIgnoreCase);
                break;
            case ProductSortField.DateAdded:
                ordered = SortCatalogDirectoryValues(items, product => ParseCatalogDirectoryDate(product.CreatedAt), ascending);
                break;
            case ProductSortField.RetailPrice:
                ordered = SortCatalogDirectoryValues(items, product => (long?)product.RetailPaisa, ascending);
                break;
            case ProductSortField.MarginPercent:
                ordered = SortCatalogDirectoryValues(items,
                    product => product.MarginKnown && product.RetailPaisa > 0 ? (decimal?)product.MarginPercent : null,
                    ascending);
                break;
            case ProductSortField.StockQuantity:
                ordered = SortCatalogDirectoryValues(items, product => (double?)product.StockBase, ascending);
                break;
            case ProductSortField.ExpiryDate:
                ordered = SortCatalogDirectoryValues(items,
                    product => ParseCatalogDirectoryDate(product.NearestExpiryDate), ascending);
                break;
            case ProductSortField.LastSoldDate:
                ordered = SortCatalogDirectoryValues(items,
                    product => ParseCatalogDirectoryDate(product.LastSoldDate), ascending);
                break;
            case ProductSortField.LastPurchaseDate:
                ordered = SortCatalogDirectoryValues(items,
                    product => ParseCatalogDirectoryDate(product.LastPurchaseDate), ascending);
                break;
            case ProductSortField.TotalSoldQuantity:
                ordered = SortCatalogDirectoryValues(items, product => (double?)product.TotalSoldBase, ascending);
                break;
            default:
                ordered = items.OrderBy(product => product.Name, StringComparer.OrdinalIgnoreCase);
                break;
        }
        return ordered.ThenBy(product => product.Name, StringComparer.OrdinalIgnoreCase).ThenBy(product => product.Id);
    }

    /// <summary>Missing dates and unknown margins stay at the bottom in either direction.</summary>
    private static IOrderedEnumerable<Product> SortCatalogDirectoryValues<T>(
        List<Product> items, Func<Product, T?> key, bool ascending) where T : struct, IComparable<T>
    {
        var knownFirst = items.OrderBy(product => key(product) is null ? 1 : 0);
        return ascending ? knownFirst.ThenBy(key) : knownFirst.ThenByDescending(key);
    }

    private static DateTime? ParseCatalogDirectoryDate(string? value) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var date)
            ? date
            : null;
}
