namespace Area11.Core.Models;

/// <summary>The independent filters offered by the Stock product directory.</summary>
public enum ProductCatalogFilter
{
    AllProducts = 0,
    InStock = 1,
    OutOfStock = 2,
    LowStock = 3,
    NearExpiry = 4,
    Expired = 5,
    UnassignedLocation = 6,
    NeverSold = 7,
    ClosedProducts = 8
}

/// <summary>The field selected first in the Stock sort control.</summary>
public enum ProductSortField
{
    Name = 0,
    DateAdded = 1,
    RetailPrice = 2,
    MarginPercent = 3,
    StockQuantity = 4,
    ExpiryDate = 5,
    LastSoldDate = 6,
    LastPurchaseDate = 7,
    TotalSoldQuantity = 8
}

public enum ProductSortDirection
{
    Ascending = 0,
    Descending = 1
}
