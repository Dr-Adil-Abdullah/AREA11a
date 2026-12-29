using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Area11.Desktop.Views;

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

    public bool CanManageLocationLifecycle => _user.IsOwner && _locationEditorLoaded && CanEditCurrentProduct;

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

    private void NotifyLocationAccess()
    {
        OnPropertyChanged(nameof(CanManageLocationLifecycle));
    }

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
        NotifyLocationAccess();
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
        NotifyLocationAccess();
        _locationTotalStockBase = data.TotalStockBase;
        _locationCabinets.AddRange(data.Cabinets);
        _locationBatches.AddRange(data.Batches);
        foreach (var batch in data.Batches) LocationBatches.Add(batch);
        foreach (var line in data.Lines) LocationLines.Add(CreateLocationLine(line));
        LocationEditorHint = productId.Value == 0
            ? "Save the product first. Then choose Receive in Purchase to enter its batch, quantity, rate and Cabinet → Bin. Locations never creates stock."
            : data.TotalStockBase <= 0
                ? "This product has no batch yet. Choose Receive in Purchase to enter its first batch; Locations only divides existing stock."
                : "Add one line per Cabinet → Bin → Batch. To assign existing stock, choose the batch and quantity from Unassigned, then Save product. To transfer a saved quantity, change its Cabinet/Bin and Save. Remove / unassign previews quantity returned to Unassigned. Total Stock never changes.";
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
        if (!CanEditCurrentProduct)
        {
            SetStatus("Open Product before changing a batch. Old batches stay closed until deliberately reopened.", true);
            return;
        }
        var closing = batch.Active;
        var message = closing
            ? "Close batch " + batch.BatchNo + "? Every active assigned bin quantity must be zero. History and old assignments are retained; Unassigned stock and Total Stock are not moved automatically."
            : "Reopen batch " + batch.BatchNo + "? Old location assignments remain inactive until deliberately assigned again.";
        if (MessageBox.Show(message, closing ? "Close batch" : "Reopen batch", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        if (!RefreshEditorAccess()) return;
        if (!CanEditCurrentProduct)
        {
            SetStatus("Open Product before changing a batch. Old batches stay closed until deliberately reopened.", true);
            LoadLocationEditor(productId);
            return;
        }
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
        if (!CanEditCurrentProduct)
        {
            SetStatus("Open Product before adding or changing locations.", true);
            return;
        }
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
        // A saved row is never removed by an ordinary product save. Route it through the
        // owner-only preview/confirmation workflow; only a new draft row is removed locally.
        if (line?.LocationId is int)
        {
            ManualUnassignLocation(line);
            return;
        }
        if (!RefreshEditorAccess()) return;
        if (!CanEditCurrentProduct)
        {
            SetStatus("Open Product before changing a location draft.", true);
            return;
        }
        if (line is null || !LocationLines.Remove(line)) return;
        RefreshLocationDraftTotals();
        OnPropertyChanged(nameof(HasLocationLines));
        OnPropertyChanged(nameof(HasNoLocationLines));
        SetStatus("Location line removed from this draft. Save product to commit the removal; old audit rows are retained.", false);
    }

    private void ManualUnassignLocation(ProductLocationLineViewModel? line)
    {
        if (line?.CurrentLine is not { } current || line.LocationId is not int locationId)
        {
            SetStatus("Choose a saved location row first. New draft rows cannot be unassigned.", true);
            return;
        }
        if (!_user.IsOwner)
        {
            SetStatus("Only the owner can manually unassign stock.", true);
            return;
        }
        // Refresh first: another window may have closed the product since this form opened.
        // Only then may the owner use the deliberate reopen route instead of unassigning stock.
        if (!RefreshEditorAccess()) return;
        if (!CanEditCurrentProduct)
        {
            SetStatus("Open Product before returning assigned quantity to Unassigned.", true);
            return;
        }
        if (line.CabinetId != current.CabinetId || line.BinId != current.BinId || line.BatchId != current.BatchId)
        {
            SetStatus("Undo the draft Cabinet/Bin/Batch change before Manual unassign. Save a transfer separately; this action will not discard that draft.", true);
            return;
        }
        if (!Qty.TryParse(line.QuantityText, out var quantity) || !double.IsFinite(quantity) || quantity <= 0)
        {
            SetStatus("Enter the quantity to move back to Unassigned; it must be greater than zero.", true);
            return;
        }

        var input = new ManualUnassignInput
        {
            Lines = new List<ManualUnassignLineInput>
            {
                new()
                {
                    LocationId = locationId,
                    QuantityBase = quantity,
                    ExpectedQtyBase = line.OriginalQuantityBase
                }
            },
            Reason = "Product Edit → Locations — " + current.BatchNo,
            Confirm = false
        };
        var preview = _services.LocationManagement.Preview(_user, input);
        if (!preview.Ok || preview.Value is null || preview.Value.Lines.Count != 1)
        {
            SetStatus(preview.Error ?? "The manual unassign preview could not be loaded.", true);
            return;
        }
        var affected = preview.Value.Lines[0];
        var message = affected.FullBinLabel + " / " + affected.BatchNo + "\n"
            + "Currently assigned: " + Qty.Format(affected.CurrentQtyBase) + "\n"
            + "Move to Unassigned: " + Qty.Format(affected.UnassignQtyBase) + "\n"
            + "Remaining assigned: " + Qty.Format(affected.RemainingQtyBase) + "\n"
            + "Total Stock will not change. Confirm this manual unassignment?";
        if (MessageBox.Show(message, "Preview manual unassign", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        input.Confirm = true;
        var saved = _services.LocationManagement.Execute(_user, input);
        if (!saved.Ok)
        {
            SetStatus(saved.Error ?? "Manual unassignment could not be saved; no location was changed.", true);
            return;
        }
        if (_editingId is int productId) LoadLocationEditor(productId);
        Load();
        SetStatus(saved.Warnings.FirstOrDefault() ?? "Quantity returned to Unassigned; Total Stock is unchanged.", false);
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
        if (!CanEditCurrentProduct)
        {
            SetStatus("Open Product before changing locations.", true);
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
