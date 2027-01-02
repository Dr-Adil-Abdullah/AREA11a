using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>One editable location line. Selection objects always come from the service's ID lists.</summary>
public sealed class ProductLocationLineViewModel : ObservableObject
{
    private readonly Action _changed;
    private ProductLocationCabinetOption? _selectedCabinet;
    private ProductLocationBinOption? _selectedBin;
    private ProductLocationBatchOption? _selectedBatch;
    private string _quantityText = string.Empty;
    private double _draftUnassignedBase;
    private bool _loading;

    public ProductLocationLineViewModel(Action changed)
    {
        _changed = changed;
    }

    public int? LocationId { get; private set; }
    public ProductLocationLine? CurrentLine { get; private set; }
    public double OriginalQuantityBase { get; private set; }
    public bool CanChangeBatch => LocationId is null;
    public string LocationActionText => LocationId is int ? "Manual unassign" : "Remove draft";
    public string LocationActionTooltip => LocationId is int
        ? "Preview and owner-confirm returning this quantity to Unassigned; Total Stock does not change."
        : "Remove only this unsaved draft row; it has not changed stock.";
    public string? Note { get; private set; }
    public ObservableCollection<ProductLocationCabinetOption> CabinetOptions { get; } = new();
    public ObservableCollection<ProductLocationBinOption> BinOptions { get; } = new();
    public ObservableCollection<ProductLocationBatchOption> BatchOptions { get; } = new();

    public ProductLocationCabinetOption? SelectedCabinet
    {
        get => _selectedCabinet;
        set
        {
            if (!SetProperty(ref _selectedCabinet, value)) return;
            if (_loading) return;
            _loading = true;
            try
            {
                // A cabinet change must never leave a bin from the old cabinet in the draft.
                SelectedBin = null;
                FillBinOptions();
            }
            finally { _loading = false; }
            NotifyChanged();
        }
    }

    public ProductLocationBinOption? SelectedBin
    {
        get => _selectedBin;
        set
        {
            if (!SetProperty(ref _selectedBin, value)) return;
            if (!_loading) NotifyChanged();
        }
    }

    public ProductLocationBatchOption? SelectedBatch
    {
        get => _selectedBatch;
        set
        {
            if (!SetProperty(ref _selectedBatch, value)) return;
            if (!_loading) NotifyChanged();
        }
    }

    public string QuantityText
    {
        get => _quantityText;
        set
        {
            if (SetProperty(ref _quantityText, value) && !_loading) NotifyChanged();
        }
    }

    public int? CabinetId => SelectedCabinet?.Id;
    public int? BinId => SelectedBin?.Id;
    public int? BatchId => SelectedBatch?.Id;
    public string ExpiryText => SelectedBatch?.ExpiryLabel ?? "Choose a batch";
    public string RetailText => SelectedBatch?.RetailText ?? "—";
    public string BatchTotalText => SelectedBatch?.TotalStockLabel ?? "—";
    public string UnassignedText => Qty.Format(_draftUnassignedBase);
    public string LocationPreview => SelectedCabinet is null || SelectedBin is null || SelectedBatch is null
        ? "Choose Cabinet → Bin → Batch; typed text cannot create a location."
        : SelectedCabinet.Name + " " + SelectedBin.Label + " · " + SelectedBatch.BatchNo
          + " · quantity " + (string.IsNullOrWhiteSpace(QuantityText) ? "—" : QuantityText);
    public string SearchText => string.Join(" ", SelectedCabinet?.DisplayName, SelectedBin?.DisplayName,
        SelectedBatch?.DisplayName, ExpiryText, QuantityText, LocationPreview);

    public void Load(ProductLocationLine? line, IEnumerable<ProductLocationCabinetOption> cabinets,
        IEnumerable<ProductLocationBatchOption> batches)
    {
        _loading = true;
        try
        {
            LocationId = line?.LocationId;
            CurrentLine = line;
            OriginalQuantityBase = line?.QuantityBase ?? 0d;
            Note = line?.Note;
            CabinetOptions.Clear();
            foreach (var cabinet in cabinets) CabinetOptions.Add(cabinet);
            BatchOptions.Clear();
            foreach (var batch in batches) BatchOptions.Add(batch);
            SelectedCabinet = line is null ? null : CabinetOptions.FirstOrDefault(cabinet => cabinet.Id == line.CabinetId);
            FillBinOptions();
            SelectedBin = line is null ? null : BinOptions.FirstOrDefault(bin => bin.Id == line.BinId);
            SelectedBatch = line is null ? null : BatchOptions.FirstOrDefault(batch => batch.Id == line.BatchId);
            QuantityText = line is null ? string.Empty : Qty.Edit(line.QuantityBase);
            _draftUnassignedBase = line?.UnassignedStockBase ?? 0d;
        }
        finally { _loading = false; }
        NotifyDependentProperties();
    }

    public bool TryBuildInput(out ProductLocationLineInput? input, out string? error)
    {
        input = null;
        if (SelectedCabinet is null || SelectedBin is null || SelectedBatch is null)
        {
            error = "Every location line needs an existing Cabinet, Bin and Batch. Typed text cannot create a cabinet or bin.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(QuantityText) || !Qty.TryParse(QuantityText, out var quantity)
            || !double.IsFinite(quantity) || quantity < 0)
        {
            error = "Every location line needs a quantity that is zero or more.";
            return false;
        }
        input = new ProductLocationLineInput
        {
            LocationId = LocationId,
            CabinetId = SelectedCabinet.Id,
            BinId = SelectedBin.Id,
            BatchId = SelectedBatch.Id,
            QuantityBase = quantity,
            Note = Note
        };
        error = null;
        return true;
    }

    internal void SetDraftUnassigned(double value)
    {
        if (Math.Abs(_draftUnassignedBase - value) < 0.000001) return;
        _draftUnassignedBase = value;
        OnPropertyChanged(nameof(UnassignedText));
    }

    private void FillBinOptions()
    {
        BinOptions.Clear();
        if (SelectedCabinet is null) return;
        foreach (var bin in SelectedCabinet.Bins) BinOptions.Add(bin);
    }

    private void NotifyChanged()
    {
        NotifyDependentProperties();
        _changed();
    }

    private void NotifyDependentProperties()
    {
        OnPropertyChanged(nameof(CabinetId));
        OnPropertyChanged(nameof(BinId));
        OnPropertyChanged(nameof(BatchId));
        OnPropertyChanged(nameof(CanChangeBatch));
        OnPropertyChanged(nameof(LocationActionText));
        OnPropertyChanged(nameof(LocationActionTooltip));
        OnPropertyChanged(nameof(ExpiryText));
        OnPropertyChanged(nameof(RetailText));
        OnPropertyChanged(nameof(BatchTotalText));
        OnPropertyChanged(nameof(UnassignedText));
        OnPropertyChanged(nameof(LocationPreview));
        OnPropertyChanged(nameof(SearchText));
    }
}
