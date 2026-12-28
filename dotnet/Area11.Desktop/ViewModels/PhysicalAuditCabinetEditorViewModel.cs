using Area11.Core.Models;
using Area11.Core.Services;

namespace Area11.Desktop.ViewModels;

/// <summary>Draft-only owner editor for cabinet identity and lifecycle.</summary>
public sealed class PhysicalAuditCabinetEditorViewModel : ObservableObject
{
    private readonly PhysicalAuditService _service;
    private readonly User _user;
    private PhysicalAuditCabinet? _cabinet;
    private string _cabinetName = "Cabinet";
    private string _rowsText = "1";
    private string _columnsText = "1";
    private string _summary = string.Empty;
    private string _statusText = string.Empty;
    private bool _isStatusError;
    private bool _dirty;
    private bool _canEdit;

    public PhysicalAuditCabinetEditorViewModel(PhysicalAuditService service, User user, int? cabinetId = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _user = user ?? throw new ArgumentNullException(nameof(user));
        CabinetId = cabinetId ?? 0;
        SaveCommand = new RelayCommand(Save);
        RemoveCommand = new RelayCommand(Remove);
        RestoreCommand = new RelayCommand(Restore);
        Load();
    }

    public event Action? SaveCompleted;
    public event Action<int>? CabinetSaved;

    public int CabinetId { get; private set; }
    public bool IsNewCabinet => CabinetId <= 0;
    public string WindowTitle => (IsNewCabinet ? "Add Cabinet" : "Cabinet Settings") + " — " + CabinetName;
    public string CabinetName
    {
        get => _cabinetName;
        set
        {
            if (!SetProperty(ref _cabinetName, value ?? string.Empty)) return;
            MarkChanged();
            OnPropertyChanged(nameof(WindowTitle));
        }
    }
    public string RowsText
    {
        get => _rowsText;
        set { if (SetProperty(ref _rowsText, value ?? string.Empty)) MarkChanged(); }
    }
    public string ColumnsText
    {
        get => _columnsText;
        set { if (SetProperty(ref _columnsText, value ?? string.Empty)) MarkChanged(); }
    }
    public string CabinetSummary { get => _summary; private set => SetProperty(ref _summary, value); }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public bool IsStatusError { get => _isStatusError; private set => SetProperty(ref _isStatusError, value); }
    public bool HasChanges => _dirty;
    public bool CanEdit => _canEdit;
    public bool CanSave => _canEdit && (IsNewCabinet || _cabinet?.Active == true);
    public bool CanEditDimensions => CanSave && IsNewCabinet;
    public bool CanRemove => CanSave && !IsNewCabinet;
    public bool CanRestore => CanEdit && !IsNewCabinet && _cabinet?.Active == false;
    public bool SavedSuccessfully { get; private set; }
    public int? SavedCabinetId { get; private set; }
    public RelayCommand SaveCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand RestoreCommand { get; }

    private void Load()
    {
        var layout = _service.Layout(_user);
        if (!layout.Ok || layout.Value is null)
        {
            Fail(layout.Error ?? "The cabinet layout could not be read.");
            return;
        }
        if (!IsNewCabinet)
        {
            _cabinet = layout.Value.FirstOrDefault(item => item.Id == CabinetId);
            if (_cabinet is null)
            {
                Fail("That cabinet no longer exists. Refresh and try again.");
                return;
            }
            CabinetName = _cabinet.DisplayName;
            RowsText = _cabinet.RowCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            ColumnsText = _cabinet.ColumnCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var current = _service.CurrentRun(_user);
        _canEdit = _user.IsOwner && current.Ok && current.Value is null;
        if (!current.Ok) Fail(current.Error ?? "The audit state could not be read; cabinet changes are locked.");
        else if (current.Value is not null) Fail(PhysicalAuditService.OpenAuditLayoutMessage);
        else if (!_user.IsOwner) Fail("Only the owner can change cabinets.");
        UpdateSummary();
        StatusText = IsNewCabinet
            ? "Enter a name and the initial rows/columns. Save creates a new cabinet; existing bins are never reused by name."
            : _cabinet?.Active == false
                ? "This cabinet is closed and hidden from the current board. Reopen it explicitly; only bins closed because of this cabinet reopen. Independently closed bins and old assignments stay closed."
                : "Rename the cabinet here. Use Edit Columns & Rows for row/column names, display order, additions and soft removal.";
        IsStatusError = !_canEdit || _cabinet?.Active == false;
        _dirty = false;
        OnPropertyChanged(nameof(HasChanges));
        RaiseStateProperties();
    }

    private void Save()
    {
        if (!CanSave) { RefuseEdit(); return; }
        if (IsNewCabinet)
        {
            if (!int.TryParse(RowsText, out var rows) || rows < 1
                || !int.TryParse(ColumnsText, out var columns) || columns < 1)
            {
                Fail("Rows and columns must be positive whole numbers.");
                return;
            }
            var created = _service.CreateCabinet(_user, CabinetName, rows, columns);
            if (!created.Ok) { Fail(created.Error ?? "The cabinet could not be created."); return; }
            var layout = _service.Layout(_user);
            var cabinet = layout.Ok && layout.Value is not null
                ? layout.Value.FirstOrDefault(item => item.Active
                    && string.Equals(item.Name, CabinetName.Trim(), StringComparison.OrdinalIgnoreCase))
                : null;
            if (cabinet is null)
            {
                Fail("The cabinet was created, but it could not be verified. Refresh before trying again.");
                return;
            }
            CabinetId = cabinet.Id;
            _cabinet = cabinet;
        }
        else
        {
            var renamed = _service.RenameCabinet(_user, CabinetId, CabinetName);
            if (!renamed.Ok) { Fail(renamed.Error ?? "The cabinet name could not be changed."); return; }
            if (_cabinet is not null) _cabinet.Name = CabinetName.Trim();
        }
        Complete("Cabinet saved. Stable bin IDs, quantities, ticks and audit history were retained.");
    }

    private void Remove()
    {
        if (!CanRemove) { RefuseEdit(); return; }
        var result = _service.SetCabinetActive(_user, CabinetId, false);
        if (!result.Ok) { Fail(result.Error ?? "The cabinet could not be removed."); return; }
        if (_cabinet is not null) _cabinet.Active = false;
        Complete("Cabinet closed and hidden from the current board. Its bins, quantities and history are retained; Reopen is available.");
    }

    private void Restore()
    {
        if (!CanRestore) { RefuseEdit(); return; }
        var result = _service.SetCabinetActive(_user, CabinetId, true);
        if (!result.Ok) { Fail(result.Error ?? "The cabinet could not be restored."); return; }
        if (_cabinet is not null) _cabinet.Active = true;
        Complete("Cabinet reopened. Only cabinet-caused bin closures were restored; independently closed bins and old location assignments were not restored. Counts and history were retained.");
    }

    private void Complete(string message)
    {
        _dirty = false;
        SavedSuccessfully = true;
        SavedCabinetId = CabinetId;
        StatusText = message;
        IsStatusError = false;
        UpdateSummary();
        OnPropertyChanged(nameof(HasChanges));
        RaiseStateProperties();
        SaveCompleted?.Invoke();
        CabinetSaved?.Invoke(CabinetId);
    }

    private void RefuseEdit()
    {
        if (!CanEdit) Fail(_user.IsOwner ? PhysicalAuditService.OpenAuditLayoutMessage : "Only the owner can change cabinets.");
        else Fail("This cabinet is not active. Restore it before renaming it.");
    }

    private void MarkChanged()
    {
        _dirty = true;
        OnPropertyChanged(nameof(HasChanges));
    }

    private void Fail(string message)
    {
        StatusText = message;
        IsStatusError = true;
    }

    private void UpdateSummary()
    {
        CabinetSummary = IsNewCabinet || _cabinet is null
            ? "New cabinet · initial grid size is chosen below"
            : $"{_cabinet.RowCount} rows × {_cabinet.ColumnCount} columns · stable bins and history retained · "
              + (_cabinet.Active ? "active" : "closed; reopen explicitly without restoring old assignments");
    }

    private void RaiseStateProperties()
    {
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(CanEditDimensions));
        OnPropertyChanged(nameof(CanRemove));
        OnPropertyChanged(nameof(CanRestore));
        OnPropertyChanged(nameof(IsNewCabinet));
        OnPropertyChanged(nameof(WindowTitle));
    }
}
