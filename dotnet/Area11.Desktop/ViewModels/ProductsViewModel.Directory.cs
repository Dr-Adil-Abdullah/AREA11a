using System;
using System.Collections.ObjectModel;
using Area11.Core.Models;

namespace Area11.Desktop.ViewModels;

/// <summary>Independent Stock directory filter and sort state. The two views share these rows.</summary>
public sealed partial class ProductsViewModel
{
    private ProductCatalogFilter _productFilter = ProductCatalogFilter.AllProducts;
    private ProductSortField _sortField = ProductSortField.Name;
    private ProductSortDirection _sortDirection = ProductSortDirection.Ascending;

    public string[] ProductFilterLabels { get; } = new[]
    {
        "All Products", "In Stock", "Out of Stock", "Low Stock", "Near Expiry", "Expired",
        "Unassigned Location", "Never Sold", "Closed Products"
    };

    public string[] SortFieldLabels { get; } = new[]
    {
        "Name", "Date Added", "Price (retail)", "Margin %", "Stock Quantity",
        "Expiry Date (nearest batch)", "Last Sold Date", "Last Purchase Date", "Total Sold Quantity"
    };

    public ObservableCollection<string> SortOrderLabels { get; } = new();

    public string SelectedProductFilter
    {
        get => ProductFilterLabels[(int)_productFilter];
        set
        {
            var index = Array.IndexOf(ProductFilterLabels, value);
            if (index < 0 || index > (int)ProductCatalogFilter.ClosedProducts
                || _productFilter == (ProductCatalogFilter)index) return;
            _productFilter = (ProductCatalogFilter)index;
            _showClosedProducts = _productFilter == ProductCatalogFilter.ClosedProducts;
            OnPropertyChanged(nameof(SelectedProductFilter));
            OnPropertyChanged(nameof(ShowClosedProducts));
            OnPropertyChanged(nameof(ClosedProductsButtonText));
            OnPropertyChanged(nameof(ListModeLabel));
            OnPropertyChanged(nameof(FilterText));
            OnPropertyChanged(nameof(HasFilter));
            SelectedProduct = null;
            Load();
        }
    }

    public string SelectedSortField
    {
        get => SortFieldLabels[(int)_sortField];
        set
        {
            var index = Array.IndexOf(SortFieldLabels, value);
            if (index < 0 || index > (int)ProductSortField.TotalSoldQuantity
                || _sortField == (ProductSortField)index) return;
            _sortField = (ProductSortField)index;
            OnPropertyChanged(nameof(SelectedSortField));
            UpdateSortOrderLabels();
            Load();
        }
    }

    public string SelectedSortOrder
    {
        get => SortOrderLabels.Count == 0 ? string.Empty : SortOrderLabels[(int)_sortDirection];
        set
        {
            var index = SortOrderLabels.IndexOf(value);
            if (index < 0 || index > (int)ProductSortDirection.Descending
                || _sortDirection == (ProductSortDirection)index) return;
            _sortDirection = (ProductSortDirection)index;
            OnPropertyChanged(nameof(SelectedSortOrder));
            Load();
        }
    }

    public RelayCommand ClearSortCommand { get; }

    private void UpdateSortOrderLabels()
    {
        var first = _sortField switch
        {
            ProductSortField.Name => "A to Z",
            ProductSortField.DateAdded or ProductSortField.LastSoldDate or ProductSortField.LastPurchaseDate => "Oldest First",
            ProductSortField.ExpiryDate => "Nearest Expiry First",
            _ => "Low to High"
        };
        var second = _sortField switch
        {
            ProductSortField.Name => "Z to A",
            ProductSortField.DateAdded or ProductSortField.LastSoldDate or ProductSortField.LastPurchaseDate => "Newest First",
            ProductSortField.ExpiryDate => "Farthest Expiry First",
            _ => "High to Low"
        };
        SortOrderLabels.Clear();
        SortOrderLabels.Add(first);
        SortOrderLabels.Add(second);
        OnPropertyChanged(nameof(SelectedSortOrder));
    }

    private void ClearSort()
    {
        _sortField = ProductSortField.Name;
        _sortDirection = ProductSortDirection.Ascending;
        OnPropertyChanged(nameof(SelectedSortField));
        UpdateSortOrderLabels();
        Load();
    }
}
