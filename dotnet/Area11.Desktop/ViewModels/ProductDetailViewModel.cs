using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Area11.Desktop.Views;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// "Show me everything about this medicine" - the window the stock boxes open (owner, 2026-11-30).
///
/// The owner's words: the list is boxes, a box should nearly say everything, and when he wants MORE
/// he should be able to ask - hover, double-click or right-click - and see "the whole detail". This
/// is that window. It reads, it never edits: the Edit card is a page away, and a detail view that
/// could save would be a second way to change a price without the audit the editor writes.
///
/// **What it shows, and why each part is here:**
///   * the identity - name, generic, brand, company, categories, barcode, rack/room;
///   * the pack maths - box / strip / base unit, so 10 x 50 mL is read the way the shop says it;
///   * the three prices and the cost, each through its own permission (a hidden cost says
///     "hidden", never a confident zero);
///   * the live shelf, broken into BATCHES with expiry - the part a card can never show;
///   * the supplier the shop prefers, and the credit limit that supplier gave.
/// </summary>
public sealed class ProductDetailViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly User _user;
    private readonly int _productId;
    private readonly ProductReadPurpose _purpose;

    public ProductDetailViewModel(AppServices services, User user, int productId,
        ProductReadPurpose purpose = ProductReadPurpose.Catalog)
    {
        _services = services;
        _user = user;
        _productId = productId;
        _purpose = purpose;

        RefreshCommand = new RelayCommand(Load);
        Loading = true;
        Load();
    }

    public RelayCommand RefreshCommand { get; }

    public bool Loading { get; private set; }

    public string WindowTitle { get; private set; } = "Medicine detail";

    public string Title { get; private set; } = string.Empty;

    public string Subtitle { get; private set; } = string.Empty;

    public string StatusMessage { get; private set; } = string.Empty;

    public bool HasProblem => StatusMessage.Length > 0;

    public bool HasPhoto { get; private set; }

    public string? PhotoPath { get; private set; }

    public bool HasNoPhoto => !HasPhoto;

    // ---- the facts, in the order the owner reads them ----

    public string GenericText { get; private set; } = string.Empty;

    public string BrandText { get; private set; } = string.Empty;

    public string CompanyText { get; private set; } = string.Empty;

    public string CategoriesText { get; private set; } = string.Empty;

    public string BarcodeText { get; private set; } = string.Empty;

    public string PlaceText { get; private set; } = string.Empty;

    public string PackText { get; private set; } = string.Empty;

    public string StrengthText { get; private set; } = string.Empty;

    public string RetailText { get; private set; } = string.Empty;

    public string VipText { get; private set; } = string.Empty;

    public string DoctorText { get; private set; } = string.Empty;

    public string CostText { get; private set; } = string.Empty;

    public string MarginText { get; private set; } = string.Empty;

    public string StockText { get; private set; } = string.Empty;

    public string ReorderText { get; private set; } = string.Empty;

    public string PreferredSupplierText { get; private set; } = string.Empty;

    public string TrackExpiryText { get; private set; } = string.Empty;

    public string PrescriptionText { get; private set; } = string.Empty;

    public string ActiveText { get; private set; } = string.Empty;

    /// <summary>The batches, oldest expiry first - the shelves this medicine actually sits on.</summary>
    public System.Collections.ObjectModel.ObservableCollection<BatchRow> Batches { get; } = new();

    public string BatchesEmptyText { get; private set; } = "No batch on the shelf right now.";

    /// <summary>True when the batch list is empty - the window then says why, once, above the grid.</summary>
    public bool HasNoBatches => Batches.Count == 0;

    /// <summary>Current cabinet/bin/batch assignments, read through the same purpose as the product.</summary>
    public System.Collections.ObjectModel.ObservableCollection<ProductLocationLine> Locations { get; } = new();

    public string LocationsEmptyText { get; private set; } = "No current cabinet/bin assignments.";

    public bool HasNoLocations => Locations.Count == 0;

    private void Load()
    {
        Loading = true;
        OnPropertyChanged(nameof(Loading));

        try
        {
            var result = _services.Products.Get(_user, _productId, _purpose);
            if (!result.Ok || result.Value is null)
            {
                StatusMessage = result.Error ?? "The medicine could not be read.";
                OnPropertyChanged(nameof(StatusMessage));
                OnPropertyChanged(nameof(HasProblem));
                SetLoading(false);
                return;
            }

            Fill(result.Value);
            FillBatches();
            var locationsLoaded = FillLocations();
            StatusMessage = locationsLoaded
                ? string.Empty
                : "The medicine was read, but its current locations could not be loaded. Refresh before relying on the location list.";
            OnPropertyChanged(nameof(StatusMessage));
            OnPropertyChanged(nameof(HasProblem));
        }
        catch (Exception exception)
        {
            _services.Log.Error("A medicine's detail window could not be filled.", exception);
            StatusMessage = "This medicine's detail could not be read. Nothing was changed - close the window and try again.";
            OnPropertyChanged(nameof(StatusMessage));
            OnPropertyChanged(nameof(HasProblem));
        }
        finally
        {
            SetLoading(false);
        }
    }

    private void SetLoading(bool value)
    {
        Loading = value;
        OnPropertyChanged(nameof(Loading));
    }

    private void Fill(Product product)
    {
        WindowTitle = product.Name.Length == 0 ? "Medicine detail" : product.Name;
        Title = product.Name;
        Subtitle = product.ProductChoiceLabel;
        PhotoPath = product.PhotoPath;
        HasPhoto = product.HasPhoto;

        GenericText = Dash(product.Generic);
        BrandText = Dash(product.Brand);
        CompanyText = Dash(product.CompanyName);
        CategoriesText = Dash(string.IsNullOrWhiteSpace(product.CategoryTags) ? product.CategoryName : product.CategoryTags);
        BarcodeText = Dash(product.Barcode);

        // The active cabinet/bin projection is current. RackNo/Room remain only a compatibility
        // fallback when that product has no active current location, not a second location writer.
        PlaceText = product.LocationSummaryLabel;

        PackText = product.PackLabel;
        StrengthText = Dash(product.StrengthLabel);

        RetailText = product.RetailText;
        VipText = product.VipText;
        DoctorText = product.DoctorText;

        // A hidden cost is the word "hidden", never Rs 0 - the same rule the list uses, because a
        // zero here would be read as a free medicine and then quoted to a customer.
        CostText = product.CostKnown ? product.CostText : "hidden (no cost permission)";
        MarginText = product.MarginKnown ? product.MarginLabel : "hidden";

        StockText = product.StockLabel;
        ReorderText = product.ReorderLevel <= 0 ? "Not watched" : Qty.Format(product.ReorderLevel);

        PreferredSupplierText = product.PreferredSupplierId is null ? "No preferred supplier" : "Preferred supplier set";
        TrackExpiryText = product.TrackExpiry ? "Yes - expiry is tracked" : "No - no expiry is asked";
        PrescriptionText = product.IsPrescription
            ? "Yes - eligible for Doctor points when sold with a selected Doctor"
            : "No - does not earn Doctor points";
        ActiveText = product.Active ? "Active" : "Switched off";

        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(PhotoPath));
        OnPropertyChanged(nameof(HasPhoto));
        OnPropertyChanged(nameof(HasNoPhoto));
        OnPropertyChanged(nameof(GenericText));
        OnPropertyChanged(nameof(BrandText));
        OnPropertyChanged(nameof(CompanyText));
        OnPropertyChanged(nameof(CategoriesText));
        OnPropertyChanged(nameof(BarcodeText));
        OnPropertyChanged(nameof(PlaceText));
        OnPropertyChanged(nameof(PackText));
        OnPropertyChanged(nameof(StrengthText));
        OnPropertyChanged(nameof(RetailText));
        OnPropertyChanged(nameof(VipText));
        OnPropertyChanged(nameof(DoctorText));
        OnPropertyChanged(nameof(CostText));
        OnPropertyChanged(nameof(MarginText));
        OnPropertyChanged(nameof(StockText));
        OnPropertyChanged(nameof(ReorderText));
        OnPropertyChanged(nameof(PreferredSupplierText));
        OnPropertyChanged(nameof(TrackExpiryText));
        OnPropertyChanged(nameof(PrescriptionText));
        OnPropertyChanged(nameof(ActiveText));
    }

    private bool FillLocations()
    {
        Locations.Clear();
        var result = _services.Products.GetLocationLines(_user, _productId, _purpose);
        if (!result.Ok || result.Value is null)
        {
            LocationsEmptyText = result.Error ?? "The current locations could not be read.";
            OnPropertyChanged(nameof(LocationsEmptyText));
            OnPropertyChanged(nameof(HasNoLocations));
            return false;
        }

        foreach (var line in result.Value) Locations.Add(line);
        LocationsEmptyText = Locations.Count == 0
            ? "No current cabinet/bin assignments."
            : string.Empty;
        OnPropertyChanged(nameof(LocationsEmptyText));
        OnPropertyChanged(nameof(HasNoLocations));
        return true;
    }

    private void FillBatches()
    {
        Batches.Clear();

        var rows = _services.Stock.BatchesForView(_user, _productId, _purpose);

        // A read that failed says so; it does not say "no batches", which would look like an empty
        // shelf and send the owner looking for stock he already has.
        if (!rows.Ok || rows.Value is null)
        {
            BatchesEmptyText = rows.Error ?? "The batches could not be read.";
            OnPropertyChanged(nameof(BatchesEmptyText));
            OnPropertyChanged(nameof(HasNoBatches));
            return;
        }

        foreach (var batch in rows.Value)
        {
            Batches.Add(batch);
        }

        BatchesEmptyText = Batches.Count == 0
            ? "No batch on the shelf right now."
            : string.Empty;

        OnPropertyChanged(nameof(BatchesEmptyText));
        OnPropertyChanged(nameof(HasNoBatches));
    }

    private static string Dash(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "-" : value!.Trim();
}
