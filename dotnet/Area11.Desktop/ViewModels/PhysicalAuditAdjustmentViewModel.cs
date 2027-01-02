using System.Collections.ObjectModel;
using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Services;

namespace Area11.Desktop.ViewModels;

/// <summary>A batch choice in the owner-only Adjustment popup.</summary>
public sealed class PhysicalAuditAdjustmentBatchRow
{
    public PhysicalAuditAdjustmentBatchRow(PhysicalAuditItem item) => Item = item;
    public PhysicalAuditItem Item { get; }
    public int BatchId => Item.BatchId;
    public int ProductId => Item.ProductId;
    public string ProductName => Item.ProductName;
    public string BatchNo => Item.BatchNo;
    public string DisplayName => ProductName + " / " + BatchNo;
    public double OldQuantityBase => Item.AssignedQtyBase;
    public string OldQuantityLabel => OldQuantityBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string CountedLabel => Item.CountedQtyBase?.ToString("0.##", CultureInfo.InvariantCulture) ?? "not counted";
}

/// <summary>Owner-only modal recount and Adjustment draft. Recount and Adjustment are separate commands.</summary>
public sealed class PhysicalAuditAdjustmentViewModel : ObservableObject
{
    private readonly PhysicalAuditService _service;
    private readonly User _user;
    private PhysicalAuditBin _bin = new();
    private PhysicalAuditAdjustmentBatchRow? _selectedBatch;
    private PhysicalAuditAdjustmentPreview? _preview;
    private string _recountText = string.Empty;
    private string _reasonText = string.Empty;
    private string _documentReferenceText = string.Empty;
    private string _statusText = string.Empty;
    private string _previewSummary = string.Empty;
    private string _previewKey = string.Empty;
    private string _readOnlyReason = string.Empty;
    private bool _isStatusError;
    private bool _isReadOnly;
    private bool _canManageStock;
    private bool _isHistorical;

    public PhysicalAuditAdjustmentViewModel(PhysicalAuditService service, User user, PhysicalAuditBin bin)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _user = user ?? throw new ArgumentNullException(nameof(user));
        if (bin is null) throw new ArgumentNullException(nameof(bin));
        SaveRecountCommand = new RelayCommand(SaveRecount);
        PreviewCommand = new RelayCommand(Preview);
        SaveCommand = new RelayCommand(Save);
        CancelCommand = new RelayCommand(Cancel);
        LoadDetail(bin.Id);
    }

    public event Action? SaveCompleted;
    public event Action? CancelRequested;

    public ObservableCollection<PhysicalAuditAdjustmentBatchRow> BatchChoices { get; } = new();
    public ObservableCollection<PhysicalAuditAdjustmentRecord> HistoryRows { get; } = new();
    public RelayCommand SaveRecountCommand { get; }
    public RelayCommand PreviewCommand { get; }
    public RelayCommand SaveCommand { get; }
    public RelayCommand CancelCommand { get; }

    public PhysicalAuditBin Bin => _bin;
    public string BinLabel => _bin.FullLabel;
    public string WindowTitle => "Adjustment (owner) — " + _bin.FullLabel;
    public bool IsReadOnly => _isReadOnly;
    public bool CanManageStock => _canManageStock;
    public bool IsHistorical => _isHistorical;
    public string ReadOnlyReason => _readOnlyReason;
    public bool CanAdjust => _user.IsOwner && !_isReadOnly && _canManageStock && !_isHistorical && _bin.Id > 0;
    public string OperationReason => !_user.IsOwner
        ? "Only the owner can save an Adjustment recount or stock correction."
        : _readOnlyReason.Length > 0 ? _readOnlyReason : string.Empty;
    public bool SavedSuccessfully { get; private set; }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public string PreviewSummary { get => _previewSummary; private set => SetProperty(ref _previewSummary, value); }
    public string ReasonText { get => _reasonText; set => SetProperty(ref _reasonText, value ?? string.Empty); }
    public string DocumentReferenceText { get => _documentReferenceText; set => SetProperty(ref _documentReferenceText, value ?? string.Empty); }
    public bool IsStatusError { get => _isStatusError; private set => SetProperty(ref _isStatusError, value); }

    public PhysicalAuditAdjustmentBatchRow? SelectedBatch
    {
        get => _selectedBatch;
        set
        {
            if (!SetProperty(ref _selectedBatch, value)) return;
            _preview = null;
            _previewKey = string.Empty;
            PreviewSummary = string.Empty;
            if (value is not null)
            {
                _recountText = value.Item.CountedQtyBase?.ToString("0.##", CultureInfo.InvariantCulture)
                    ?? value.OldQuantityLabel;
            }
            else _recountText = string.Empty;
            OnPropertyChanged(nameof(RecountText));
            RaiseBatchProperties();
        }
    }

    public string RecountText
    {
        get => _recountText;
        set
        {
            if (!SetProperty(ref _recountText, value ?? string.Empty)) return;
            _preview = null;
            _previewKey = string.Empty;
            PreviewSummary = string.Empty;
            OnPropertyChanged(nameof(DifferenceText));
        }
    }

    public string DifferenceText
    {
        get
        {
            if (SelectedBatch is null || !PhysicalAuditViewModel.TryParseQuantity(RecountText, out var counted, out _))
                return "—";
            var difference = counted - SelectedBatch.OldQuantityBase;
            return (difference > 0 ? "+" : string.Empty) + difference.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }

    private void LoadDetail(int binId)
    {
        var detail = _service.BinStockDetail(_user, binId);
        if (!detail.Ok || detail.Value is null)
        {
            Fail(detail.Error ?? "The Adjustment bin could not be read.");
            return;
        }
        _bin = detail.Value.Bin;
        _isReadOnly = detail.Value.IsReadOnly;
        _canManageStock = detail.Value.CanManageStock;
        _isHistorical = detail.Value.IsHistorical;
        _readOnlyReason = detail.Value.ReadOnlyReason;
        BatchChoices.Clear();
        foreach (var item in detail.Value.Items) BatchChoices.Add(new PhysicalAuditAdjustmentBatchRow(item));
        HistoryRows.Clear();
        var history = _service.AdjustmentRecords(_user, binId);
        if (history.Ok && history.Value is not null)
            foreach (var row in history.Value) HistoryRows.Add(row);
        SelectedBatch = BatchChoices.FirstOrDefault();
        OnPropertyChanged(nameof(Bin));
        OnPropertyChanged(nameof(BinLabel));
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(CanAdjust));
        OnPropertyChanged(nameof(OperationReason));
        StatusText = CanAdjust
            ? "Choose a batch, enter its physical recount, then Save recount only. Adjustment requires a separate preview and owner reason."
            : OperationReason.Length > 0 ? OperationReason : "Adjustment is not available for this bin.";
        IsStatusError = !CanAdjust;
    }

    private void RaiseBatchProperties()
    {
        OnPropertyChanged(nameof(DifferenceText));
        OnPropertyChanged(nameof(SelectedBatch));
    }

    private bool TryRecount(out double quantity)
    {
        quantity = 0d;
        if (!CanAdjust)
        {
            Fail(OperationReason.Length > 0 ? OperationReason : PhysicalAuditService.OpenAuditQuantityMessage);
            return false;
        }
        if (SelectedBatch is null)
        {
            Fail("Choose a batch first. Adjustment requires a batch.");
            return false;
        }
        if (!PhysicalAuditViewModel.TryParseQuantity(RecountText, out quantity, out var error))
        {
            Fail(SelectedBatch.ProductName + " / " + SelectedBatch.BatchNo + ": " + error);
            return false;
        }
        return true;
    }

    private void SaveRecount()
    {
        if (!TryRecount(out var quantity) || SelectedBatch is null) return;
        var batchId = SelectedBatch.BatchId;
        var result = _service.SaveRecount(_user, _bin.Id, batchId, quantity);
        if (!result.Ok)
        {
            Fail(result.Error ?? "The recount could not be saved.");
            return;
        }
        // Reload only the count projection. SaveRecount has no stock or assigned-quantity write.
        LoadDetail(_bin.Id);
        SelectedBatch = BatchChoices.FirstOrDefault(row => row.BatchId == batchId) ?? BatchChoices.FirstOrDefault();
        StatusText = "Recount saved only. Bin quantity, Total Stock and Unassigned were not changed; preview Adjustment separately.";
        IsStatusError = false;
    }

    private string CurrentKey(double quantity) => _bin.Id + "|" + SelectedBatch?.BatchId + "|"
        + SelectedBatch?.OldQuantityBase.ToString("R", CultureInfo.InvariantCulture) + "|"
        + quantity.ToString("R", CultureInfo.InvariantCulture);

    private void Preview()
    {
        if (!TryRecount(out var quantity) || SelectedBatch is null) return;
        var result = _service.PreviewAdjustment(_user, _bin.Id, SelectedBatch.BatchId, quantity);
        if (!result.Ok || result.Value is null)
        {
            Fail(result.Error ?? "The Adjustment preview could not be read.");
            return;
        }
        _preview = result.Value;
        _previewKey = CurrentKey(quantity);
        PreviewSummary = Math.Abs(result.Value.DifferenceBase) <= 0.0005d
            ? "Recount matches the current bin quantity. There is no difference to adjust."
            : "Preview only: bin " + result.Value.OldQuantityLabel + " → " + result.Value.NewQuantityLabel
                + "; difference " + result.Value.DifferenceLabel + "; Total Stock " + result.Value.TotalStockLabel
                + "; Unassigned " + result.Value.UnassignedLabel + ". No stock write yet.";
        StatusText = "Preview ready. Give a mandatory reason, then Save adjustment; Save recount only is a different command.";
        IsStatusError = false;
        OnPropertyChanged(nameof(DifferenceText));
    }

    private void Save()
    {
        if (!TryRecount(out var quantity) || SelectedBatch is null || _preview is null) return;
        if (!string.Equals(_previewKey, CurrentKey(quantity), StringComparison.Ordinal) || _preview.BatchId != SelectedBatch.BatchId)
        {
            Fail("Preview the current recount again before Save adjustment.");
            return;
        }
        if (string.IsNullOrWhiteSpace(ReasonText))
        {
            Fail("A mandatory reason is required for Adjustment. Nothing was changed.");
            return;
        }
        var result = _service.AdjustStock(_user, new PhysicalAuditAdjustmentInput
        {
            BinId = _bin.Id, BatchId = SelectedBatch.BatchId,
            ExpectedOldQuantityBase = _preview.OldQuantityBase,
            RecountedQuantityBase = _preview.NewQuantityBase,
            ExpectedDifferenceBase = _preview.DifferenceBase,
            Reason = ReasonText, DocumentReference = DocumentReferenceText
        });
        if (!result.Ok || result.Value is null)
        {
            Fail(result.Error ?? "The Adjustment could not be saved.");
            return;
        }
        SavedSuccessfully = true;
        StatusText = "Adjustment saved atomically. Returning to the same cabinet/bin and refreshing map quantities.";
        IsStatusError = false;
        SaveCompleted?.Invoke();
    }

    private void Cancel()
    {
        // Deliberately no service call: both the recount draft and Adjustment draft are discarded.
        SavedSuccessfully = false;
        CancelRequested?.Invoke();
    }

    private void Fail(string message)
    {
        StatusText = message;
        IsStatusError = true;
    }
}
