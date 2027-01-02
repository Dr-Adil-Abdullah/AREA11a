using System.Collections.ObjectModel;
using Area11.Core.Models;

namespace Area11.Desktop.ViewModels;

// empty-page: none - this is a draft picker inside PurchasesView, not a standalone page.
/// <summary>
/// Cabinet → Bin choices for the purchase line still being entered. This is a draft only: no
/// batch, stock movement or location row is written until PurchaseService saves the delivery.
/// </summary>
public sealed class PurchaseLineDraftViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly User _user;
    private bool _loading;
    private ProductLocationCabinetOption? _selectedCabinet;
    private ProductLocationBinOption? _selectedBin;
    private string? _loadError;

    public PurchaseLineDraftViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;
    }

    public ObservableCollection<ProductLocationCabinetOption> CabinetOptions { get; } = new();
    public ObservableCollection<ProductLocationBinOption> BinOptions { get; } = new();

    public ProductLocationCabinetOption? SelectedCabinet
    {
        get => _selectedCabinet;
        set
        {
            if (!SetProperty(ref _selectedCabinet, value) || _loading) return;
            _loadError = null;
            // A cabinet change must never leave a bin from the previous cabinet in this line.
            SelectedBin = null;
            FillBinOptions();
            NotifyLocationChanged();
        }
    }

    public ProductLocationBinOption? SelectedBin
    {
        get => _selectedBin;
        set
        {
            if (!SetProperty(ref _selectedBin, value) || _loading) return;
            _loadError = null;
            NotifyLocationChanged();
        }
    }

    public int? BinId => SelectedBin?.Id;

    public string LocationStatus
    {
        get
        {
            if (_loadError is not null) return _loadError;
            if (SelectedCabinet is null && SelectedBin is null)
                return "Unassigned — no Cabinet → Bin selected; quantity will remain Unassigned.";
            if (SelectedCabinet is null || SelectedBin is null)
                return "Choose both Cabinet and Bin, or clear Cabinet for Unassigned.";
            return SelectedBin.FullLabel + " — quantity will be allocated here when Purchase is saved.";
        }
    }

    public string? ValidationError
    {
        get
        {
            if (_loadError is not null) return _loadError;
            if (SelectedCabinet is null && SelectedBin is null) return null;
            if (SelectedCabinet is null || SelectedBin is null)
                return "Choose both Cabinet and Bin, or clear Cabinet for Unassigned.";
            if (!SelectedCabinet.Active || !SelectedBin.Active)
                return "The selected cabinet or bin is inactive. Choose an active location or clear both for Unassigned.";
            return null;
        }
    }

    public bool IsLocationError => ValidationError is not null;

    /// <summary>Load choices without inventing a default bin. Null/zero means explicit Unassigned.</summary>
    public void Load(int productId, int? selectedBinId, int? selectedCabinetId = null)
    {
        _loading = true;
        _loadError = null;
        try
        {
            CabinetOptions.Clear();
            BinOptions.Clear();
            SelectedCabinet = null;
            SelectedBin = null;
            if (productId <= 0) return;

            var result = _services.Products.GetLocationChoices(_user, ProductReadPurpose.Purchase, productId);
            if (!result.Ok || result.Value is null)
            {
                _loadError = result.Error ?? "Cabinet and bin choices could not be loaded. Choose Unassigned or refresh before adding this line.";
                return;
            }

            foreach (var cabinetOption in result.Value.Cabinets) CabinetOptions.Add(cabinetOption);
            var selectedCabinet = selectedBinId is > 0
                ? CabinetOptions.FirstOrDefault(option => option.Bins.Any(bin => bin.Id == selectedBinId))
                : selectedCabinetId is > 0
                    ? CabinetOptions.FirstOrDefault(option => option.Id == selectedCabinetId)
                    : null;
            if (selectedCabinet is null)
            {
                if (selectedBinId is > 0 || selectedCabinetId is > 0)
                    _loadError = "The previously chosen cabinet/bin is no longer available. Choose another location or clear both for Unassigned.";
                return;
            }

            SelectedCabinet = selectedCabinet;
            foreach (var bin in selectedCabinet.Bins) BinOptions.Add(bin);
            if (selectedBinId is int binId)
            {
                SelectedBin = BinOptions.FirstOrDefault(bin => bin.Id == binId);
                if (binId > 0 && SelectedBin is null)
                    _loadError = "The previously chosen bin is no longer available. Choose another location or clear both for Unassigned.";
            }
        }
        finally
        {
            _loading = false;
            NotifyLocationChanged();
        }
    }

    public void ClearLocation()
    {
        _loading = true;
        _loadError = null;
        try
        {
            SelectedCabinet = null;
            SelectedBin = null;
            BinOptions.Clear();
        }
        finally
        {
            _loading = false;
            NotifyLocationChanged();
        }
    }

    private void FillBinOptions()
    {
        BinOptions.Clear();
        if (SelectedCabinet is null) return;
        foreach (var bin in SelectedCabinet.Bins) BinOptions.Add(bin);
    }

    private void NotifyLocationChanged()
    {
        OnPropertyChanged(nameof(BinId));
        OnPropertyChanged(nameof(LocationStatus));
        OnPropertyChanged(nameof(ValidationError));
        OnPropertyChanged(nameof(IsLocationError));
    }
}
