using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>One editable draft row. It is never written until the popup's Save command succeeds.</summary>
public sealed class PhysicalAuditStockRow : ObservableObject
{
    private string _quantityText;
    private bool _isSelected;
    private bool _confirmExpired;

    public PhysicalAuditStockRow(PhysicalAuditItem item)
    {
        BatchId = item.BatchId;
        ProductId = item.ProductId;
        ProductName = item.ProductName;
        BatchNo = item.BatchNo;
        ExpiryDate = item.ExpiryDate;
        RetailPaisa = item.RetailPaisa;
        TotalStockBase = item.TotalStockBase;
        UnassignedQtyBase = item.UnassignedQtyBase;
        OriginalQuantityBase = item.AssignedQtyBase;
        ExpiryState = item.ExpiryState;
        WarningText = item.ExpiryWarning;
        IsExpired = item.HasIssue("Expired");
        IsNearExpiry = item.HasIssue("Near Expiry");
        _quantityText = item.AssignedQtyBase.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public PhysicalAuditStockRow(PhysicalAuditBatchOption option)
    {
        BatchId = option.BatchId;
        ProductId = option.ProductId;
        ProductName = option.ProductName;
        BatchNo = option.BatchNo;
        ExpiryDate = option.ExpiryDate;
        RetailPaisa = option.RetailPaisa;
        TotalStockBase = option.TotalStockBase;
        UnassignedQtyBase = option.UnassignedQtyBase;
        ExpiryState = option.ExpiryState;
        WarningText = option.WarningText;
        IsExpired = option.IsExpired;
        IsNearExpiry = option.IsNearExpiry;
        IsNew = true;
        _quantityText = string.Empty;
    }

    public int BatchId { get; }
    public int ProductId { get; }
    public string ProductName { get; }
    public string BatchNo { get; }
    public string? ExpiryDate { get; }
    public long RetailPaisa { get; }
    public double TotalStockBase { get; }
    public double UnassignedQtyBase { get; }
    public double OriginalQuantityBase { get; }
    public string ExpiryState { get; }
    public string WarningText { get; }
    public bool IsExpired { get; }
    public bool IsNearExpiry { get; }
    public bool IsNew { get; }
    public string PriceText => Money.Format(RetailPaisa);
    public string TotalStockLabel => Qty.Format(TotalStockBase);
    public string UnassignedLabel => Qty.Format(UnassignedQtyBase);
    public string QuantityLabel => OriginalQuantityBase.ToString("0.##", CultureInfo.InvariantCulture);

    public string QuantityText
    {
        get => _quantityText;
        set => SetProperty(ref _quantityText, value ?? string.Empty);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool ConfirmExpired
    {
        get => _confirmExpired;
        set => SetProperty(ref _confirmExpired, value);
    }
}

/// <summary>Large modal bin details and draft-only Add Existing Product workflow.</summary>
// empty-page: none - this modal always has a selected bin and an explicit read-only or error state.
public sealed class PhysicalAuditBinStockViewModel : ObservableObject
{
    private readonly PhysicalAuditService _service;
    private readonly User _user;
    private readonly int _binId;
    private readonly int? _cabinetId;
    private readonly int? _rowNumber;
    private readonly int? _columnNumber;
    private readonly int? _runId;
    private readonly string? _asOfDate;
    private PhysicalAuditBin _bin = new();
    private PhysicalAuditProductChoice? _selectedProduct;
    private string _productSearchText = string.Empty;
    private string _batchSearchText = string.Empty;
    private string _reasonText = string.Empty;
    private string _documentReferenceText = string.Empty;
    private string _statusText = string.Empty;
    private bool _isStatusError;
    private bool _loading;

    public PhysicalAuditBinStockViewModel(PhysicalAuditService service, User user, PhysicalAuditBin bin,
        int? runId = null, string? asOfDate = null)
        : this(service, user, bin.Id, bin.CabinetId, bin.RowNumber, bin.ColumnNumber, runId, asOfDate)
    {
    }

    public PhysicalAuditBinStockViewModel(PhysicalAuditService service, User user, int binId,
        int? cabinetId = null, int? rowNumber = null, int? columnNumber = null,
        int? runId = null, string? asOfDate = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _user = user ?? throw new ArgumentNullException(nameof(user));
        _binId = binId;
        _cabinetId = cabinetId;
        _rowNumber = rowNumber;
        _columnNumber = columnNumber;
        _runId = runId;
        _asOfDate = asOfDate;
        SaveCommand = new RelayCommand(Save);
        CancelCommand = new RelayCommand(Cancel);
        TransferCommand = new RelayCommand(RequestTransfer);
        AdjustmentCommand = new RelayCommand(RequestAdjustment);
        ToggleBinStateCommand = new RelayCommand(ToggleBinState);
        KeepClosedIndependentlyCommand = new RelayCommand(KeepClosedIndependently);
        SearchProductsCommand = new RelayCommand(SearchProducts);
        SearchBatchesCommand = new RelayCommand(SearchBatchOptions);
        ChooseProductCommand = new RelayCommand<PhysicalAuditProductChoice>(ChooseProduct);
        AddSelectedBatchesCommand = new RelayCommand(AddSelectedBatches);
        RemoveRowCommand = new RelayCommand<PhysicalAuditStockRow>(RemoveRow);
        _loading = true;
        try { LoadDetail(); }
        finally { _loading = false; }
        SearchProducts();
    }

    public event Action? SaveCompleted;
    public event Action? CancelRequested;
    public event Action? TransferRequested;
    public event Action? AdjustmentRequested;

    internal PhysicalAuditService Service => _service;
    internal User User => _user;

    public ObservableCollection<PhysicalAuditStockRow> DraftRows { get; } = new();
    public ObservableCollection<PhysicalAuditStockRow> BatchChoices { get; } = new();
    public ObservableCollection<PhysicalAuditProductChoice> ProductChoices { get; } = new();
    public ObservableCollection<PhysicalAuditLocationHistory> HistoryRows { get; } = new();
    public ObservableCollection<PhysicalAuditAdjustmentRecord> AdjustmentRows { get; } = new();

    public RelayCommand SaveCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand TransferCommand { get; }
    public RelayCommand AdjustmentCommand { get; }
    public RelayCommand ToggleBinStateCommand { get; }
    public RelayCommand KeepClosedIndependentlyCommand { get; }
    public RelayCommand SearchProductsCommand { get; }
    public RelayCommand SearchBatchesCommand { get; }
    public RelayCommand<PhysicalAuditProductChoice> ChooseProductCommand { get; }
    public RelayCommand AddSelectedBatchesCommand { get; }
    public RelayCommand<PhysicalAuditStockRow> RemoveRowCommand { get; }

    public PhysicalAuditBin Bin => _bin;
    public string CabinetName => _bin.CabinetName;
    public string BinLabel => _bin.FullLabel;
    public string WindowTitle => "Bin details — " + CabinetName + " / " + _bin.LocationLabel;
    public bool IsReadOnly { get; private set; }
    public bool CanManageStock { get; private set; }
    public bool CanChangeBinState { get; private set; }
    public bool CanKeepClosedIndependently { get; private set; }
    public bool IsHistorical { get; private set; }
    public bool IsRecovery { get; private set; }
    public string ContainedItemsHeading => IsRecovery
        ? "Retained products and batches (read-only evidence)"
        : "Contained products and batches";
    public string RecoveryHint => IsRecovery
        ? "These retained rows are not current assignments. Reopen the bin or its parent before making a new assignment."
        : string.Empty;
    public string BinStateLabel => _bin.Active ? "Active bin" : "Closed bin — stock editing is disabled";
    public string ToggleBinStateText => _bin.Active ? "Close bin" : "Reopen bin";
    public string ReadOnlyReason { get; private set; } = string.Empty;
    public string StockOperationHint => CanManageStock
        ? "Transfer and Adjustment open separate popups; the main map stays clean. Preview first; Cancel writes nothing."
        : IsHistorical
            ? "Historical details are read-only. Open the current board for Transfer or Adjustment."
            : ReadOnlyReason.StartsWith("An audit is open", StringComparison.Ordinal)
                ? ReadOnlyReason + " Transfer and Adjustment are disabled; complete or close the audit first."
                : ReadOnlyReason.Length > 0
                    ? ReadOnlyReason + " Transfer and Adjustment are disabled."
                    : "Transfer and Adjustment are unavailable for this bin.";
    public bool SavedSuccessfully { get; private set; }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public bool IsStatusError { get => _isStatusError; private set => SetProperty(ref _isStatusError, value); }

    public string ProductSearchText
    {
        get => _productSearchText;
        set
        {
            if (!SetProperty(ref _productSearchText, value ?? string.Empty) || _loading) return;
            SearchProducts();
        }
    }

    public string BatchSearchText
    {
        get => _batchSearchText;
        set
        {
            if (!SetProperty(ref _batchSearchText, value ?? string.Empty) || _loading) return;
            SearchBatchOptions();
        }
    }

    public PhysicalAuditProductChoice? SelectedProduct
    {
        get => _selectedProduct;
        private set => SetProperty(ref _selectedProduct, value);
    }

    public string ReasonText
    {
        get => _reasonText;
        set => SetProperty(ref _reasonText, value ?? string.Empty);
    }

    public string DocumentReferenceText
    {
        get => _documentReferenceText;
        set => SetProperty(ref _documentReferenceText, value ?? string.Empty);
    }

    private void ToggleBinState()
    {
        if (!CanChangeBinState)
        {
            Fail(ReadOnlyReason.Length > 0
                ? ReadOnlyReason
                : "Only the owner can close or reopen a current bin while no audit is open and its parent layout is usable.");
            return;
        }
        var closing = _bin.Active;
        var message = closing
            ? "Close this bin? Every active assigned quantity must be zero. History and old assignments are retained; Unassigned stock and Total Stock are not moved automatically."
            : "Reopen this bin? Old location assignments stay inactive until you deliberately assign them again.";
        if (MessageBox.Show(message, closing ? "Close bin" : "Reopen bin", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        var result = _service.SetBinActive(_user, _bin.Id, !closing);
        if (!result.Ok)
        {
            Fail(result.Error ?? "The bin state could not be changed.");
            return;
        }
        LoadDetail();
        StatusText = closing
            ? "Bin closed. History is retained; reopen it explicitly when needed. No stock was moved."
            : "Bin reopened. Old assignments remain inactive until deliberately assigned again.";
        IsStatusError = false;
        SavedSuccessfully = true;
        // Return a true result so the existing window refreshes the cabinet map after the state write.
        SaveCompleted?.Invoke();
    }

    private void KeepClosedIndependently()
    {
        if (!CanKeepClosedIndependently)
        {
            Fail("Only the owner can keep a cabinet-caused closed bin independent while no audit is open.");
            return;
        }
        var message = "Keep this bin closed independently? Cabinet reopening will not restore it. Old assignments and history remain retained.";
        if (MessageBox.Show(message, "Keep bin closed independently", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        var result = _service.SetBinActive(_user, _bin.Id, false);
        if (!result.Ok)
        {
            Fail(result.Error ?? "The independent bin closure could not be saved.");
            return;
        }
        LoadDetail();
        StatusText = "Bin kept closed independently. Cabinet reopening will not restore it; old assignments remain inactive.";
        IsStatusError = false;
        SavedSuccessfully = true;
        SaveCompleted?.Invoke();
    }

    private void RequestTransfer()
    {
        if (!CanManageStock)
        {
            Fail(StockOperationHint);
            return;
        }
        TransferRequested?.Invoke();
    }

    private void RequestAdjustment()
    {
        if (!CanManageStock)
        {
            Fail(StockOperationHint);
            return;
        }
        AdjustmentRequested?.Invoke();
    }

    private void LoadDetail()
    {
        var result = _service.BinStockDetail(_user, _binId, _cabinetId, _rowNumber, _columnNumber,
            _runId, _asOfDate);
        if (!result.Ok || result.Value is null)
        {
            Fail(result.Error ?? "The bin details could not be read.");
            return;
        }
        _bin = result.Value.Bin;
        IsReadOnly = result.Value.IsReadOnly;
        CanManageStock = result.Value.CanManageStock && !result.Value.IsReadOnly;
        CanChangeBinState = result.Value.CanChangeBinState;
        CanKeepClosedIndependently = result.Value.CanKeepClosedIndependently;
        IsHistorical = result.Value.IsHistorical;
        IsRecovery = result.Value.IsRecovery;
        ReadOnlyReason = result.Value.ReadOnlyReason;
        DraftRows.Clear();
        foreach (var item in result.Value.Items) DraftRows.Add(new PhysicalAuditStockRow(item));
        HistoryRows.Clear();
        foreach (var row in result.Value.History) HistoryRows.Add(row);
        AdjustmentRows.Clear();
        foreach (var row in result.Value.Adjustments) AdjustmentRows.Add(row);
        if (CanManageStock)
            StatusText = "Review the draft, then Save. Total Stock never changes; Cancel writes nothing.";
        else
        {
            StatusText = ReadOnlyReason;
            IsStatusError = true;
        }
        OnPropertyChanged(nameof(Bin));
        OnPropertyChanged(nameof(CabinetName));
        OnPropertyChanged(nameof(BinLabel));
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(CanManageStock));
        OnPropertyChanged(nameof(CanChangeBinState));
        OnPropertyChanged(nameof(CanKeepClosedIndependently));
        OnPropertyChanged(nameof(IsRecovery));
        OnPropertyChanged(nameof(ContainedItemsHeading));
        OnPropertyChanged(nameof(RecoveryHint));
        OnPropertyChanged(nameof(BinStateLabel));
        OnPropertyChanged(nameof(ToggleBinStateText));
        OnPropertyChanged(nameof(IsReadOnly));
        OnPropertyChanged(nameof(IsHistorical));
        OnPropertyChanged(nameof(ReadOnlyReason));
        OnPropertyChanged(nameof(StockOperationHint));
    }

    private void SearchProducts()
    {
        if (_loading) return;
        var result = _service.ProductChoices(_user, _productSearchText);
        if (!result.Ok || result.Value is null)
        {
            Fail(result.Error ?? "The product search could not be read.");
            return;
        }
        ProductChoices.Clear();
        foreach (var product in result.Value) ProductChoices.Add(product);
        BatchChoices.Clear();
        SelectedProduct = null;
        _batchSearchText = string.Empty;
        OnPropertyChanged(nameof(BatchSearchText));
        if (!IsReadOnly)
        {
            StatusText = ProductChoices.Count == 0
                ? "No active product name matches. Closed products are not listed."
                : "Type a product name; choose one to list its active batches.";
            IsStatusError = false;
        }
    }

    private void ChooseProduct(PhysicalAuditProductChoice? product)
    {
        if (product is null || IsReadOnly) return;
        SelectedProduct = product;
        _batchSearchText = string.Empty;
        OnPropertyChanged(nameof(BatchSearchText));
        SearchBatchOptions();
    }

    private void SearchBatchOptions()
    {
        if (SelectedProduct is null || IsReadOnly || _loading) return;
        var result = _service.BatchOptions(_user, SelectedProduct.ProductId, _batchSearchText);
        if (!result.Ok || result.Value is null)
        {
            Fail(result.Error ?? "The batch list could not be read.");
            return;
        }
        BatchChoices.Clear();
        foreach (var batch in result.Value) BatchChoices.Add(new PhysicalAuditStockRow(batch));
        StatusText = BatchChoices.Count == 0
            ? "No active batch name matches for this product."
            : "Select one or more batches and enter an individual quantity for each.";
        IsStatusError = false;
    }

    private void AddSelectedBatches()
    {
        if (IsReadOnly || !CanManageStock)
        {
            Fail(ReadOnlyReason.Length > 0 ? ReadOnlyReason : PhysicalAuditService.OpenAuditQuantityMessage);
            return;
        }
        var selected = BatchChoices.Where(row => row.IsSelected).ToList();
        if (selected.Count == 0)
        {
            Fail("Select at least one batch first.");
            return;
        }
        var additions = new List<PhysicalAuditStockRow>();
        foreach (var row in selected)
        {
            if (DraftRows.Any(item => item.BatchId == row.BatchId))
            {
                Fail(row.ProductName + " / " + row.BatchNo + " is already in this bin draft. The same batch cannot appear twice.");
                return;
            }
            if (!PhysicalAuditViewModel.TryParseQuantity(row.QuantityText, out var quantity, out var error)
                || quantity <= 0)
            {
                Fail(row.BatchNo + ": enter a quantity greater than zero, or clear the selection. " + error);
                return;
            }
            if (row.IsExpired && !row.ConfirmExpired)
            {
                Fail(row.ProductName + " / " + row.BatchNo + " is EXPIRED. Tick its explicit confirmation before adding it.");
                return;
            }
            var addition = new PhysicalAuditStockRow(new PhysicalAuditBatchOption
            {
                BatchId = row.BatchId, ProductId = row.ProductId, ProductName = row.ProductName,
                BatchNo = row.BatchNo, ExpiryDate = row.ExpiryDate, RetailPaisa = row.RetailPaisa,
                TotalStockBase = row.TotalStockBase, UnassignedQtyBase = row.UnassignedQtyBase,
                IsExpired = row.IsExpired, IsNearExpiry = row.IsNearExpiry
            });
            addition.QuantityText = row.QuantityText;
            addition.ConfirmExpired = row.ConfirmExpired;
            additions.Add(addition);
        }
        foreach (var addition in additions) DraftRows.Add(addition);
        foreach (var row in selected)
        {
            row.IsSelected = false;
            row.QuantityText = string.Empty;
            row.ConfirmExpired = false;
        }
        StatusText = additions.Count + " batch(es) added to the draft. Review quantities and Save; nothing is written yet.";
        IsStatusError = false;
    }

    private void RemoveRow(PhysicalAuditStockRow? row)
    {
        if (row is null) return;
        if (IsReadOnly || !CanManageStock)
        {
            Fail(ReadOnlyReason.Length > 0 ? ReadOnlyReason : PhysicalAuditService.OpenAuditQuantityMessage);
            return;
        }
        if (row.IsNew)
        {
            DraftRows.Remove(row);
            StatusText = "New draft row removed. No database write was made.";
        }
        else
        {
            row.QuantityText = "0";
            StatusText = "Marked for removal. Save returns this quantity to Unassigned; Total Stock stays unchanged.";
        }
        IsStatusError = false;
    }

    private void Save()
    {
        if (IsReadOnly || !CanManageStock)
        {
            Fail(ReadOnlyReason.Length > 0 ? ReadOnlyReason : PhysicalAuditService.OpenAuditQuantityMessage);
            return;
        }
        var inputs = new List<PhysicalAuditBinQuantityInput>();
        foreach (var row in DraftRows)
        {
            if (!PhysicalAuditViewModel.TryParseQuantity(row.QuantityText, out var quantity, out var error))
            {
                Fail(row.ProductName + " / " + row.BatchNo + ": " + error);
                return;
            }
            if (row.IsNew && quantity <= 0)
            {
                Fail(row.ProductName + " / " + row.BatchNo + ": a new batch needs a quantity greater than zero, or remove its draft row.");
                return;
            }
            inputs.Add(new PhysicalAuditBinQuantityInput
            {
                BatchId = row.BatchId, QuantityBase = quantity, ConfirmExpired = row.ConfirmExpired
            });
        }
        var result = _service.SaveBinStock(_user, new PhysicalAuditBinStockInput
        {
            BinId = _bin.Id, CabinetId = _bin.CabinetId, RowNumber = _bin.RowNumber, ColumnNumber = _bin.ColumnNumber,
            Quantities = inputs, Reason = ReasonText, DocumentReference = DocumentReferenceText
        });
        if (!result.Ok)
        {
            Fail(result.Error ?? "The bin quantities could not be saved.");
            return;
        }
        SavedSuccessfully = true;
        StatusText = "Saved. Quantity moved only between Unassigned and this bin; Total Stock is unchanged.";
        IsStatusError = false;
        SaveCompleted?.Invoke();
    }

    private void Cancel()
    {
        // Deliberately no service call: closing the popup cannot create, update, or delete anything.
        SavedSuccessfully = false;
        CancelRequested?.Invoke();
    }

    private void Fail(string message)
    {
        StatusText = message;
        IsStatusError = true;
    }
}
