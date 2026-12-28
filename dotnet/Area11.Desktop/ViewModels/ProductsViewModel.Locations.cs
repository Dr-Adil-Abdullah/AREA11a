using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

public sealed partial class ProductsViewModel
{
    private readonly List<ProductLocationCabinetOption> _locationCabinets = new();
    private readonly List<ProductLocationBatchOption> _locationBatches = new();
    private bool _locationEditorLoaded;
    private bool _updatingLocationDraft;
    private double _locationTotalStockBase;
    private string _locationSearchText = string.Empty;
    private string _locationTotalStockText = "0";
    private string _locationAssignedText = "0";
    private string _locationUnassignedText = "0";
    private string _locationEditorHint = "Open Product Edit → Locations to assign existing cabinets, bins and batches.";

    public ObservableCollection<ProductLocationLineViewModel> LocationLines { get; } = new();

    public ObservableCollection<ProductLocationBatchOption> LocationBatches { get; } = new();

    public bool CanManageLocationLifecycle => _user.IsOwner && _locationEditorLoaded;

    public RelayCommand<ProductLocationBatchOption> ToggleBatchStateCommand { get; private set; } = null!;

    public RelayCommand AddLocationLineCommand { get; private set; } = null!;
    public RelayCommand<ProductLocationLineViewModel> RemoveLocationLineCommand { get; private set; } = null!;

    public string LocationSearchText
    {
        get => _locationSearchText;
        set
        {
            if (SetProperty(ref _locationSearchText, value)) ApplyLocationLineFilter();
        }
    }

    public string LocationTotalStockText
    {
        get => _locationTotalStockText;
        private set => SetProperty(ref _locationTotalStockText, value);
    }

    public string LocationAssignedText
    {
        get => _locationAssignedText;
        private set => SetProperty(ref _locationAssignedText, value);
    }

    public string LocationUnassignedText
    {
        get => _locationUnassignedText;
        private set => SetProperty(ref _locationUnassignedText, value);
    }

    public string LocationEditorHint
    {
        get => _locationEditorHint;
        private set => SetProperty(ref _locationEditorHint, value);
    }

    public bool HasLocationLines => LocationLines.Count > 0;
    public bool HasNoLocationLines => !HasLocationLines;

    private void InitializeLocationCommands()
    {
        ToggleBatchStateCommand = new RelayCommand<ProductLocationBatchOption>(ToggleBatchState);
        AddLocationLineCommand = new RelayCommand(AddLocationLine);
        RemoveLocationLineCommand = new RelayCommand<ProductLocationLineViewModel>(RemoveLocationLine);
    }

    private void LoadLocationEditor(int? productId)
    {
        LocationLines.Clear();
        LocationBatches.Clear();
        _locationCabinets.Clear();
        _locationBatches.Clear();
        _locationEditorLoaded = false;
        OnPropertyChanged(nameof(CanManageLocationLifecycle));
        _locationTotalStockBase = 0d;
        LocationSearchText = string.Empty;
        if (productId is null)
        {
            LocationEditorHint = "The editor was invalidated. Reopen Product Edit before saving.";
            RefreshLocationDraftTotals();
            return;
        }

        var result = _services.Products.GetLocationEditor(_user, productId.Value);
        if (!result.Ok || result.Value is null)
        {
            LocationEditorHint = result.Error ?? "The location editor could not be loaded. Refresh before saving.";
            RefreshLocationDraftTotals();
            SetStatus(LocationEditorHint, true);
            return;
        }

        var data = result.Value;
        _locationEditorLoaded = true;
        OnPropertyChanged(nameof(CanManageLocationLifecycle));
        _locationTotalStockBase = data.TotalStockBase;
        _locationCabinets.AddRange(data.Cabinets);
        _locationBatches.AddRange(data.Batches);
        foreach (var batch in data.Batches) LocationBatches.Add(batch);
        foreach (var line in data.Lines) LocationLines.Add(CreateLocationLine(line));
        LocationEditorHint = productId.Value == 0
            ? "Save the product first. Then choose Receive in Purchase to enter its batch, quantity, rate and Cabinet → Bin. Locations never creates stock."
            : data.TotalStockBase <= 0
                ? "This product has no batch yet. Choose Receive in Purchase to enter its first batch; Locations only divides existing stock."
                : "Add one line per Cabinet → Bin → Batch. Remove takes a line out. Save product commits the product and every line together. Locations never changes total stock.";
        RefreshLocationDraftTotals();
        OnPropertyChanged(nameof(HasLocationLines));
        OnPropertyChanged(nameof(HasNoLocationLines));
    }

    private ProductLocationLineViewModel CreateLocationLine(ProductLocationLine? line = null)
    {
        var row = new ProductLocationLineViewModel(() =>
        {
            if (_updatingLocationDraft) return;
            RefreshLocationDraftTotals();
            ApplyLocationLineFilter();
        });
        row.Load(line, _locationCabinets, _locationBatches);
        return row;
    }

    private void ToggleBatchState(ProductLocationBatchOption? batch)
    {
        if (batch is null || !_locationEditorLoaded || _editingId is not int productId || productId <= 0)
        {
            SetStatus("Open a saved product’s Locations tab before changing a batch.", true);
            return;
        }
        if (!_user.IsOwner)
        {
            SetStatus("Only the owner can close or reopen a batch.", true);
            return;
        }
        var closing = batch.Active;
        var message = closing
            ? "Close batch " + batch.BatchNo + "? Every active assigned bin quantity must be zero. History and old assignments are retained; Unassigned stock and Total Stock are not moved automatically."
            : "Reopen batch " + batch.BatchNo + "? Old location assignments remain inactive until deliberately assigned again.";
        if (MessageBox.Show(message, closing ? "Close batch" : "Reopen batch", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        if (!RefreshEditorAccess()) return;
        var result = _services.Products.SetBatchActive(_user, batch.Id, !closing);
        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The batch state could not be changed.", true);
            LoadLocationEditor(productId);
            return;
        }
        LoadLocationEditor(productId);
        SetStatus(closing
            ? "Batch " + batch.BatchNo + " was closed. History is retained; no stock was moved."
            : "Batch " + batch.BatchNo + " was reopened. Old assignments were not reactivated.", false);
    }

    private void AddLocationLine()
    {
        if (!RefreshEditorAccess()) return;
        if (_editingId is not int productId || productId <= 0)
        {
            SetStatus("Save the product first. Use Receive in Purchase for its first batch; no Cabinet/Bin location draft is kept without a batch.", true);
            return;
        }
        if (!_locationEditorLoaded)
        {
            SetStatus("The location editor is not loaded. Refresh before adding a line.", true);
            return;
        }
        if (_locationBatches.Count == 0)
        {
            SetStatus("No batch exists for this product. Use Receive in Purchase for its first batch; no Cabinet/Bin location draft is kept without a batch.", true);
            return;
        }
        LocationLines.Add(CreateLocationLine());
        RefreshLocationDraftTotals();
        OnPropertyChanged(nameof(HasLocationLines));
        OnPropertyChanged(nameof(HasNoLocationLines));
        SetStatus("New location line. Choose an existing Cabinet, then its Bin, then Batch and Quantity.", false);
    }

    private void RemoveLocationLine(ProductLocationLineViewModel? line)
    {
        if (!RefreshEditorAccess()) return;
        if (line is null || !LocationLines.Remove(line)) return;
        RefreshLocationDraftTotals();
        OnPropertyChanged(nameof(HasLocationLines));
        OnPropertyChanged(nameof(HasNoLocationLines));
        SetStatus("Location line removed from this draft. Save product to commit the removal; old audit rows are retained.", false);
    }

    private void ApplyLocationLineFilter()
    {
        var view = CollectionViewSource.GetDefaultView(LocationLines);
        var term = LocationSearchText.Trim();
        view.Filter = term.Length == 0
            ? null
            : item => item is ProductLocationLineViewModel line
              && line.SearchText.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        view.Refresh();
    }

    private bool TryBuildLocationInputs(out List<ProductLocationLineInput> inputs)
    {
        inputs = new List<ProductLocationLineInput>();
        if (!_locationEditorLoaded)
        {
            SetStatus("The location editor is not loaded. Refresh Product Edit before saving; no changes were made.", true);
            return false;
        }

        var pairs = new HashSet<(int BinId, int BatchId)>();
        var locationIds = new HashSet<int>();
        var batchTotals = new Dictionary<int, double>();
        var batchStock = new Dictionary<int, double>();
        for (var index = 0; index < LocationLines.Count; index++)
        {
            var line = LocationLines[index];
            if (!line.TryBuildInput(out var input, out var error))
            {
                SetStatus("Location line " + (index + 1) + ": " + error, true);
                return false;
            }
            if (input is null) continue;
            if (!line.SelectedCabinet!.Active || !line.SelectedBin!.Active || !line.SelectedBatch!.Active)
            {
                SetStatus("Location line " + (index + 1) + ": choose an active cabinet, bin and batch.", true);
                return false;
            }
            if (input.LocationId is int locationId && !locationIds.Add(locationId))
            {
                SetStatus("Location line " + (index + 1) + ": the same saved row was selected twice.", true);
                return false;
            }
            var pair = (input.BinId, input.BatchId);
            if (!pairs.Add(pair))
            {
                SetStatus("Location line " + (index + 1) + ": the same bin and batch cannot appear twice.", true);
                return false;
            }
            if (!batchStock.TryGetValue(input.BatchId, out var total))
            {
                total = line.SelectedBatch.TotalStockBase;
                batchStock[input.BatchId] = total;
            }
            var newTotal = batchTotals.TryGetValue(input.BatchId, out var previous) ? previous + input.QuantityBase : input.QuantityBase;
            if (newTotal > 0 && newTotal > total + 0.0005d)
            {
                SetStatus("Location line " + (index + 1) + ": Assigned cannot exceed the batch Total Stock. Reduce a quantity or choose another batch.", true);
                return false;
            }
            batchTotals[input.BatchId] = newTotal;
            inputs.Add(input);
        }
        return true;
    }

    private void RefreshLocationDraftTotals()
    {
        if (_updatingLocationDraft) return;
        _updatingLocationDraft = true;
        try
        {
            var assignedByBatch = new Dictionary<int, double>();
            var assigned = 0d;
            foreach (var line in LocationLines)
            {
                if (line.SelectedBatch is not { } batch
                    || !Qty.TryParse(line.QuantityText, out var quantity)
                    || !double.IsFinite(quantity) || quantity < 0) continue;
                assigned += quantity;
                assignedByBatch[batch.Id] = assignedByBatch.TryGetValue(batch.Id, out var old) ? old + quantity : quantity;
            }
            LocationTotalStockText = Qty.Format(_locationTotalStockBase);
            LocationAssignedText = Qty.Format(assigned);
            LocationUnassignedText = Qty.Format(_locationTotalStockBase - assigned);
            foreach (var line in LocationLines)
            {
                var batch = line.SelectedBatch;
                line.SetDraftUnassigned(batch is null
                    ? 0d
                    : batch.TotalStockBase - (assignedByBatch.TryGetValue(batch.Id, out var quantity) ? quantity : 0d));
            }
        }
        finally { _updatingLocationDraft = false; }
        OnPropertyChanged(nameof(HasLocationLines));
        OnPropertyChanged(nameof(HasNoLocationLines));
    }
}
