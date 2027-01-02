using System.Collections.ObjectModel;
using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Services;

namespace Area11.Desktop.ViewModels;

/// <summary>One selectable source batch. Editing this row never writes until Preview/Send.</summary>
public sealed class PhysicalAuditTransferRow : ObservableObject
{
    private bool _isSelected;
    private string _quantityText;

    public PhysicalAuditTransferRow(PhysicalAuditItem item)
    {
        BatchId = item.BatchId;
        ProductId = item.ProductId;
        ProductName = item.ProductName;
        BatchNo = item.BatchNo;
        AvailableQuantityBase = item.AssignedQtyBase;
        TotalStockBase = item.TotalStockBase;
        UnassignedQtyBase = item.UnassignedQtyBase;
        _quantityText = item.AssignedQtyBase.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public int BatchId { get; }
    public int ProductId { get; }
    public string ProductName { get; }
    public string BatchNo { get; }
    public double AvailableQuantityBase { get; }
    public double TotalStockBase { get; }
    public double UnassignedQtyBase { get; }
    public string AvailableLabel => AvailableQuantityBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string TotalStockLabel => TotalStockBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string UnassignedLabel => UnassignedQtyBase.ToString("0.##", CultureInfo.InvariantCulture);

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string QuantityText
    {
        get => _quantityText;
        set => SetProperty(ref _quantityText, value ?? string.Empty);
    }
}

/// <summary>Modal Transfer draft launched from the existing bin-details popup.</summary>
public sealed class PhysicalAuditTransferViewModel : ObservableObject
{
    private readonly PhysicalAuditService _service;
    private readonly User _user;
    private readonly List<PhysicalAuditTransferBinChoice> _allDestinations = new();
    private PhysicalAuditBin _bin = new();
    private PhysicalAuditCabinet? _selectedDestinationCabinet;
    private PhysicalAuditTransferBinChoice? _selectedDestinationBin;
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
    private bool _loading;

    public PhysicalAuditTransferViewModel(PhysicalAuditService service, User user, PhysicalAuditBin sourceBin)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _user = user ?? throw new ArgumentNullException(nameof(user));
        if (sourceBin is null) throw new ArgumentNullException(nameof(sourceBin));
        PreviewCommand = new RelayCommand(Preview);
        SendCommand = new RelayCommand(Send);
        CancelCommand = new RelayCommand(Cancel);
        _loading = true;
        try { Load(sourceBin); }
        finally { _loading = false; }
    }

    public event Action? SaveCompleted;
    public event Action? CancelRequested;

    public ObservableCollection<PhysicalAuditTransferRow> SourceRows { get; } = new();
    public ObservableCollection<PhysicalAuditCabinet> DestinationCabinets { get; } = new();
    public ObservableCollection<PhysicalAuditTransferBinChoice> DestinationBins { get; } = new();
    public ObservableCollection<PhysicalAuditTransferLinePreview> PreviewLines { get; } = new();

    public RelayCommand PreviewCommand { get; }
    public RelayCommand SendCommand { get; }
    public RelayCommand CancelCommand { get; }

    public PhysicalAuditBin Bin => _bin;
    public string SourceLabel => _bin.FullLabel;
    public string WindowTitle => "Transfer stock — " + _bin.FullLabel;
    public bool IsReadOnly => _isReadOnly;
    public bool CanManageStock => _canManageStock;
    public bool IsHistorical => _isHistorical;
    public string ReadOnlyReason => _readOnlyReason;
    public bool CanTransfer => !_isReadOnly && _canManageStock && !_isHistorical && _bin.Id > 0;
    public bool SavedSuccessfully { get; private set; }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public string PreviewSummary { get => _previewSummary; private set => SetProperty(ref _previewSummary, value); }
    public string ReasonText { get => _reasonText; set => SetProperty(ref _reasonText, value ?? string.Empty); }
    public string DocumentReferenceText { get => _documentReferenceText; set => SetProperty(ref _documentReferenceText, value ?? string.Empty); }
    public bool IsStatusError { get => _isStatusError; private set => SetProperty(ref _isStatusError, value); }

    public PhysicalAuditCabinet? SelectedDestinationCabinet
    {
        get => _selectedDestinationCabinet;
        set
        {
            if (!SetProperty(ref _selectedDestinationCabinet, value) || _loading) return;
            ApplyDestinationBins();
        }
    }

    public PhysicalAuditTransferBinChoice? SelectedDestinationBin
    {
        get => _selectedDestinationBin;
        set => SetProperty(ref _selectedDestinationBin, value);
    }

    private void Load(PhysicalAuditBin sourceBin)
    {
        var detail = _service.BinStockDetail(_user, sourceBin.Id, sourceBin.CabinetId,
            sourceBin.RowNumber, sourceBin.ColumnNumber);
        if (!detail.Ok || detail.Value is null)
        {
            Fail(detail.Error ?? "The source bin could not be read.");
            return;
        }
        _bin = detail.Value.Bin;
        _isReadOnly = detail.Value.IsReadOnly;
        _canManageStock = detail.Value.CanManageStock;
        _isHistorical = detail.Value.IsHistorical;
        _readOnlyReason = detail.Value.ReadOnlyReason;
        SourceRows.Clear();
        foreach (var item in detail.Value.Items.Where(item => item.AssignedQtyBase > 0.0005d))
            SourceRows.Add(new PhysicalAuditTransferRow(item));

        var layout = _service.Layout(_user);
        if (layout.Ok && layout.Value is not null)
        {
            foreach (var cabinet in layout.Value.Where(cabinet => cabinet.Active))
                DestinationCabinets.Add(cabinet);
        }
        var choices = _service.TransferBinChoices(_user);
        if (choices.Ok && choices.Value is not null)
            _allDestinations.AddRange(choices.Value.Where(choice => choice.BinId != _bin.Id));
        if (DestinationCabinets.Count > 0) SelectedDestinationCabinet = DestinationCabinets[0];
        ApplyDestinationBins();
        OnPropertyChanged(nameof(Bin));
        OnPropertyChanged(nameof(SourceLabel));
        OnPropertyChanged(nameof(WindowTitle));
        OnPropertyChanged(nameof(CanTransfer));
        StatusText = CanTransfer
            ? "Choose a destination cabinet and bin, select one or more source batches, then Preview. Nothing is written yet."
            : _readOnlyReason.Length > 0 ? _readOnlyReason : "Transfer is not available for this bin.";
        IsStatusError = !CanTransfer;
    }

    private void ApplyDestinationBins()
    {
        DestinationBins.Clear();
        SelectedDestinationBin = null;
        if (SelectedDestinationCabinet is { } cabinet)
        {
            foreach (var choice in _allDestinations.Where(choice => choice.CabinetId == cabinet.Id))
                DestinationBins.Add(choice);
        }
        OnPropertyChanged(nameof(DestinationBins));
    }

    private bool TryBuildInput(out PhysicalAuditTransferInput? input)
    {
        input = null;
        if (!CanTransfer)
        {
            Fail(_readOnlyReason.Length > 0 ? _readOnlyReason : PhysicalAuditService.OpenAuditQuantityMessage);
            return false;
        }
        if (SelectedDestinationBin is null)
        {
            Fail("Choose the destination cabinet and bin from the dropdowns. Manual bin names are not accepted.");
            return false;
        }
        var lines = new List<PhysicalAuditTransferLineInput>();
        foreach (var row in SourceRows.Where(row => row.IsSelected))
        {
            if (!PhysicalAuditViewModel.TryParseQuantity(row.QuantityText, out var quantity, out var error)
                || quantity <= 0)
            {
                Fail(row.ProductName + " / " + row.BatchNo + ": enter a quantity greater than zero. " + error);
                return false;
            }
            if (quantity > row.AvailableQuantityBase + 0.0005d)
            {
                Fail(row.ProductName + " / " + row.BatchNo + ": quantity exceeds the available source quantity "
                    + row.AvailableLabel + ".");
                return false;
            }
            lines.Add(new PhysicalAuditTransferLineInput { BatchId = row.BatchId, QuantityBase = quantity });
        }
        if (lines.Count == 0)
        {
            Fail("Select at least one source batch.");
            return false;
        }
        input = new PhysicalAuditTransferInput
        {
            SourceBinId = _bin.Id, DestinationBinId = SelectedDestinationBin.BinId, Lines = lines,
            Reason = ReasonText, DocumentReference = DocumentReferenceText
        };
        return true;
    }

    private static string InputKey(PhysicalAuditTransferInput input) => input.SourceBinId + ">" + input.DestinationBinId
        + "|" + (input.Reason ?? string.Empty) + "|" + (input.DocumentReference ?? string.Empty) + "|"
        + string.Join(";", input.Lines.OrderBy(line => line.BatchId).Select(line =>
            line.BatchId.ToString(CultureInfo.InvariantCulture) + "="
            + line.QuantityBase.ToString("R", CultureInfo.InvariantCulture)));

    private void Preview()
    {
        if (!TryBuildInput(out var input) || input is null) return;
        var result = _service.PreviewTransfer(_user, input);
        if (!result.Ok || result.Value is null)
        {
            Fail(result.Error ?? "The transfer preview could not be read.");
            return;
        }
        PreviewLines.Clear();
        foreach (var line in result.Value.Lines) PreviewLines.Add(line);
        _previewKey = InputKey(input);
        PreviewSummary = result.Value.TotalStockUnchanged && result.Value.UnassignedUnchanged
            ? "Preview only: Total Stock and Unassigned stay unchanged. Review both sides before Send."
            : "Preview error: the stock invariant did not remain unchanged. Do not send.";
        StatusText = "Preview ready for " + result.Value.SourceLabel + " → " + result.Value.DestinationLabel
            + ". No database write has been made.";
        IsStatusError = false;
    }

    private void Send()
    {
        if (!TryBuildInput(out var input) || input is null) return;
        if (!string.Equals(_previewKey, InputKey(input), StringComparison.Ordinal))
        {
            Fail("Preview the current destination and quantities first. The draft changed after the last preview.");
            return;
        }
        var result = _service.TransferStock(_user, input);
        if (!result.Ok || result.Value is null)
        {
            Fail(result.Error ?? "The transfer could not be saved.");
            return;
        }
        SavedSuccessfully = true;
        StatusText = "Transfer saved. Returning to the same source cabinet/bin and refreshing map quantities.";
        IsStatusError = false;
        SaveCompleted?.Invoke();
    }

    private void Cancel()
    {
        // Deliberately no service call: Cancel discards only this in-memory draft.
        SavedSuccessfully = false;
        CancelRequested?.Invoke();
    }

    private void Fail(string message)
    {
        StatusText = message;
        IsStatusError = true;
    }
}
