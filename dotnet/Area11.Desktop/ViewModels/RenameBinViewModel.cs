using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;

namespace Area11.Desktop.ViewModels;

/// <summary>Draft-only Rename Bin popup. Clear to Auto is an explicit saved operation.</summary>
public sealed class RenameBinViewModel : ObservableObject
{
    private readonly PhysicalAuditService _service;
    private readonly User _user;
    private readonly PhysicalAuditBin _bin;
    private string _customName;
    private string _originalName;
    private string _reason = string.Empty;
    private string _documentReference = string.Empty;
    private string _preview = string.Empty;
    private string _statusText = string.Empty;
    private bool _isStatusError;
    private bool _dirty;
    private bool _canEdit;

    public RenameBinViewModel(PhysicalAuditService service, User user, PhysicalAuditBin bin)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _user = user ?? throw new ArgumentNullException(nameof(user));
        _bin = bin ?? throw new ArgumentNullException(nameof(bin));
        _customName = bin.CustomName ?? string.Empty;
        _originalName = _customName;
        SaveCommand = new RelayCommand(() => SaveCore(_customName));
        ClearToAutoCommand = new RelayCommand(() => SaveCore(string.Empty));
        LoadHistory();
        var current = _service.CurrentRun(_user);
        _canEdit = _user.IsOwner && current.Ok && current.Value is null;
        if (!current.Ok) Fail(current.Error ?? "The audit state could not be read; renaming is locked.");
        else if (current.Value is not null) Fail(PhysicalAuditService.OpenAuditLayoutMessage);
        else if (!_user.IsOwner) Fail("Only the owner can rename a bin.");
        UpdatePreview();
    }

    public event Action? SaveCompleted;
    public event Action? CancelRequested;

    public int BinId => _bin.Id;
    public string CabinetName => _bin.CabinetName;
    public string WindowTitle => "Rename Bin — " + _bin.CabinetName;
    public string StableLabel => PhysicalAuditLocationLabels.Build(_bin.RowNumber, _bin.ColumnNumber,
        _bin.RowName, _bin.ColumnName, null, _service.LocationNameOrderSetting);
    public string CustomName
    {
        get => _customName;
        set
        {
            if (!SetProperty(ref _customName, value ?? string.Empty)) return;
            _dirty = !string.Equals(_customName, _originalName, StringComparison.Ordinal);
            OnPropertyChanged(nameof(HasChanges));
            UpdatePreview();
        }
    }
    public string Reason { get => _reason; set { if (SetProperty(ref _reason, value ?? string.Empty)) MarkChanged(); } }
    public string DocumentReference { get => _documentReference; set { if (SetProperty(ref _documentReference, value ?? string.Empty)) MarkChanged(); } }
    public string Preview { get => _preview; private set => SetProperty(ref _preview, value); }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public bool IsStatusError { get => _isStatusError; private set => SetProperty(ref _isStatusError, value); }
    public bool HasChanges => _dirty;
    public bool CanEdit => _canEdit;
    public bool SavedSuccessfully { get; private set; }
    public ObservableCollection<PhysicalAuditLocationHistory> LocationHistoryRows { get; } = new();
    public RelayCommand SaveCommand { get; }
    public RelayCommand ClearToAutoCommand { get; }

    private void LoadHistory()
    {
        LocationHistoryRows.Clear();
        var result = _service.LocationHistory(_user, _bin.Id);
        if (!result.Ok || result.Value is null) return;
        foreach (var row in result.Value) LocationHistoryRows.Add(row);
    }

    private void SaveCore(string? name)
    {
        if (!_canEdit)
        {
            Fail(_user.IsOwner ? PhysicalAuditService.OpenAuditLayoutMessage : "Only the owner can rename a bin.");
            return;
        }
        if (!_bin.IsPersistent)
        {
            Fail("The blank cell must be prepared before it can be renamed.");
            return;
        }
        var result = _service.RenameBin(_user, _bin.Id, name, Reason, DocumentReference);
        if (!result.Ok)
        {
            Fail(result.Error ?? "The bin name could not be changed.");
            return;
        }
        _originalName = name ?? string.Empty;
        CustomName = _originalName;
        _dirty = false;
        SavedSuccessfully = true;
        OnPropertyChanged(nameof(HasChanges));
        StatusText = string.IsNullOrWhiteSpace(name)
            ? "Custom name cleared. The automatic label was restored; bin identity and history were retained."
            : "Bin renamed. Old and new labels remain in location history.";
        IsStatusError = false;
        LoadHistory();
        SaveCompleted?.Invoke();
    }

    private void MarkChanged()
    {
        _dirty = true;
        OnPropertyChanged(nameof(HasChanges));
    }

    private void UpdatePreview()
    {
        var label = PhysicalAuditLocationLabels.Build(_bin.RowNumber, _bin.ColumnNumber,
            _bin.RowName, _bin.ColumnName, CustomName, _service.LocationNameOrderSetting);
        Preview = PhysicalAuditLocationLabels.FullLabel(_bin.CabinetName, label)
            + (string.IsNullOrWhiteSpace(CustomName) ? " (automatic)" : " (custom name)");
    }

    private void Fail(string message)
    {
        StatusText = message;
        IsStatusError = true;
    }
}
