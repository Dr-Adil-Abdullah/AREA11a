using System.Collections.ObjectModel;
using System.ComponentModel;
using Area11.Core.Models;
using Area11.Core.Services;

namespace Area11.Desktop.ViewModels;

/// <summary>Draft-only owner editor for the Edit Columns & Rows popup.</summary>
public sealed class PhysicalAuditLocationEditorViewModel : ObservableObject
{
    private readonly PhysicalAuditService _service;
    private readonly User _user;
    private readonly List<PhysicalAuditDimension> _allRows = new();
    private readonly List<PhysicalAuditDimension> _allColumns = new();
    private readonly HashSet<int> _removedRowIds = new();
    private readonly HashSet<int> _removedColumnIds = new();
    private bool _dirty;
    private bool _auditLocked;
    private bool _canEdit;
    private string _cabinetName = string.Empty;
    private string _locationPreview = string.Empty;
    private string _statusText = string.Empty;
    private bool _isStatusError;

    public PhysicalAuditLocationEditorViewModel(PhysicalAuditService service, User user, int cabinetId)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _user = user ?? throw new ArgumentNullException(nameof(user));
        CabinetId = cabinetId;
        AddRowCommand = new RelayCommand(AddRow);
        AddColumnCommand = new RelayCommand(AddColumn);
        SaveCommand = new RelayCommand(Save);
        DeleteRowCommand = new RelayCommand<PhysicalAuditDimension>(dimension => Delete(LocationRows, _allRows, _removedRowIds, dimension, "row"));
        DeleteColumnCommand = new RelayCommand<PhysicalAuditDimension>(dimension => Delete(LocationColumns, _allColumns, _removedColumnIds, dimension, "column"));
        MoveRowUpCommand = new RelayCommand<PhysicalAuditDimension>(dimension => Move(LocationRows, dimension, -1));
        MoveRowDownCommand = new RelayCommand<PhysicalAuditDimension>(dimension => Move(LocationRows, dimension, 1));
        MoveColumnUpCommand = new RelayCommand<PhysicalAuditDimension>(dimension => Move(LocationColumns, dimension, -1));
        MoveColumnDownCommand = new RelayCommand<PhysicalAuditDimension>(dimension => Move(LocationColumns, dimension, 1));
        Load();
    }

    public event Action? SaveCompleted;
    public event Action? CancelRequested;

    public int CabinetId { get; }
    public ObservableCollection<PhysicalAuditDimension> LocationRows { get; } = new();
    public ObservableCollection<PhysicalAuditDimension> LocationColumns { get; } = new();
    public RelayCommand AddRowCommand { get; }
    public RelayCommand AddColumnCommand { get; }
    public RelayCommand SaveCommand { get; }
    public RelayCommand<PhysicalAuditDimension> DeleteRowCommand { get; }
    public RelayCommand<PhysicalAuditDimension> DeleteColumnCommand { get; }
    public RelayCommand<PhysicalAuditDimension> MoveRowUpCommand { get; }
    public RelayCommand<PhysicalAuditDimension> MoveRowDownCommand { get; }
    public RelayCommand<PhysicalAuditDimension> MoveColumnUpCommand { get; }
    public RelayCommand<PhysicalAuditDimension> MoveColumnDownCommand { get; }

    public string CabinetName { get => _cabinetName; private set => SetProperty(ref _cabinetName, value); }
    public string WindowTitle => "Edit Columns & Rows — " + CabinetName;
    public string LocationPreview { get => _locationPreview; private set => SetProperty(ref _locationPreview, value); }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public bool IsStatusError { get => _isStatusError; private set => SetProperty(ref _isStatusError, value); }
    public bool HasChanges => _dirty;
    public bool CanEdit => _canEdit;
    public bool IsAuditLocked => _auditLocked;
    public string AuditLockMessage => PhysicalAuditService.OpenAuditLayoutMessage;
    public bool SavedSuccessfully { get; private set; }

    private void Load()
    {
        var layout = _service.Layout(_user);
        if (!layout.Ok || layout.Value is null)
        {
            _canEdit = false;
            StatusText = layout.Error ?? "The cabinet layout could not be read.";
            IsStatusError = true;
            return;
        }
        var cabinet = layout.Value.FirstOrDefault(item => item.Id == CabinetId && item.Active);
        if (cabinet is null)
        {
            _canEdit = false;
            StatusText = "That cabinet is not active or no longer exists.";
            IsStatusError = true;
            return;
        }
        CabinetName = cabinet.DisplayName;
        foreach (var row in cabinet.Rows) _allRows.Add(Draft(row));
        foreach (var column in cabinet.Columns) _allColumns.Add(Draft(column));
        foreach (var row in _allRows.Where(item => item.Active)) LocationRows.Add(row);
        foreach (var column in _allColumns.Where(item => item.Active)) LocationColumns.Add(column);

        var current = _service.CurrentRun(_user);
        _auditLocked = !current.Ok || current.Value is not null;
        _canEdit = _user.IsOwner && !_auditLocked;
        if (!current.Ok)
        {
            StatusText = current.Error ?? "The audit state could not be read; layout changes are locked.";
            IsStatusError = true;
        }
        else if (_auditLocked)
        {
            StatusText = AuditLockMessage;
            IsStatusError = true;
        }
        else if (!_user.IsOwner)
        {
            StatusText = "Only the owner can change layout and names.";
            IsStatusError = true;
        }
        UpdatePreview();
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(IsAuditLocked));
        OnPropertyChanged(nameof(WindowTitle));
    }

    private PhysicalAuditDimension Draft(PhysicalAuditDimension source)
    {
        var clone = new PhysicalAuditDimension
        {
            Id = source.Id, Number = source.Number, CustomName = source.CustomName,
            Active = source.Active, SortOrder = source.SortOrder
        };
        clone.PropertyChanged += OnDraftDimensionChanged;
        return clone;
    }

    private void OnDraftDimensionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PhysicalAuditDimension.CustomName)
            or nameof(PhysicalAuditDimension.Number) or nameof(PhysicalAuditDimension.SortOrder))
            MarkChanged();
        UpdatePreview();
    }

    private void MarkChanged()
    {
        _dirty = true;
        OnPropertyChanged(nameof(HasChanges));
    }

    private void AddRow()
    {
        if (!CanEdit) { RefuseEdit(); return; }
        var number = PhysicalAuditLayoutRules.NextRowNumber(_allRows);
        if (number == int.MaxValue) { Fail("That grid has reached its maximum row number."); return; }
        var row = Draft(new PhysicalAuditDimension { Number = number, Active = true, SortOrder = LocationRows.Count + 1 });
        _allRows.Add(row);
        LocationRows.Add(row);
        MarkChanged();
        UpdatePreview();
        StatusText = $"Row {number} added to the draft. Save to keep it; Cancel discards it.";
        IsStatusError = false;
    }

    private void AddColumn()
    {
        if (!CanEdit) { RefuseEdit(); return; }
        var number = PhysicalAuditLayoutRules.NextColumnNumber(_allColumns);
        if (number == int.MaxValue) { Fail("That grid has reached its maximum column number."); return; }
        var suggestion = PhysicalAuditLayoutRules.SuggestColumnName(_allColumns, out var ownerNameRequired);
        var column = Draft(new PhysicalAuditDimension
        {
            Number = number, CustomName = suggestion, Active = true, SortOrder = LocationColumns.Count + 1
        });
        _allColumns.Add(column);
        LocationColumns.Add(column);
        MarkChanged();
        UpdatePreview();
        StatusText = ownerNameRequired
            ? "Enter a custom column name. Automatic naming is not available for CA/CB-style names."
            : $"Column {number} added to the draft. Save to keep it; Cancel discards it.";
        IsStatusError = ownerNameRequired;
    }

    private void Delete(ObservableCollection<PhysicalAuditDimension> visible,
        List<PhysicalAuditDimension> all, HashSet<int> removed, PhysicalAuditDimension? dimension, string kind)
    {
        if (dimension is null || !CanEdit) { RefuseEdit(); return; }
        if (!visible.Remove(dimension)) return;
        if (dimension.Id > 0) removed.Add(dimension.Id);
        else all.Remove(dimension);
        MarkChanged();
        UpdatePreview();
        StatusText = $"The {kind} was removed from the draft. Save to apply; Cancel restores it by closing without saving.";
        IsStatusError = false;
    }

    private void Move(ObservableCollection<PhysicalAuditDimension> dimensions,
        PhysicalAuditDimension? dimension, int delta)
    {
        if (dimension is null || !CanEdit) { RefuseEdit(); return; }
        var index = dimensions.IndexOf(dimension);
        var destination = index + delta;
        if (index < 0 || destination < 0 || destination >= dimensions.Count) return;
        dimensions.Move(index, destination);
        for (var position = 0; position < dimensions.Count; position++)
            dimensions[position].SortOrder = position + 1;
        MarkChanged();
        UpdatePreview();
        StatusText = "Display order changed in the draft. Stable row/column numbers and bin IDs were not changed.";
        IsStatusError = false;
    }

    private void Save()
    {
        if (!CanEdit) { RefuseEdit(); return; }
        var result = _service.SaveLocationLayout(_user, new PhysicalAuditLocationNameInput
        {
            CabinetId = CabinetId,
            Rows = LocationRows.Select(Copy).ToList(),
            Columns = LocationColumns.Select(Copy).ToList(),
            RemovedRowIds = _removedRowIds.ToList(),
            RemovedColumnIds = _removedColumnIds.ToList()
        });
        if (!result.Ok)
        {
            Fail(result.Error ?? "The layout could not be saved. Review the message and try again.");
            return;
        }
        _dirty = false;
        SavedSuccessfully = true;
        OnPropertyChanged(nameof(HasChanges));
        StatusText = "Layout saved. The cabinet map will refresh; stable IDs and old history were retained.";
        IsStatusError = false;
        SaveCompleted?.Invoke();
    }

    private void RefuseEdit()
    {
        if (_auditLocked) Fail(AuditLockMessage);
        else Fail("Only the owner can change layout and names.");
    }

    private void Fail(string message)
    {
        StatusText = message;
        IsStatusError = true;
    }

    private void UpdatePreview()
    {
        if (LocationRows.Count == 0 || LocationColumns.Count == 0)
        {
            LocationPreview = "Add at least one row and one column to preview labels.";
            return;
        }
        var examples = new List<string>();
        foreach (var row in LocationRows.Take(2))
        foreach (var column in LocationColumns.Take(2))
        {
            examples.Add(PhysicalAuditLocationLabels.Build(row.Number, column.Number,
                row.CustomName, column.CustomName, null, _service.LocationNameOrderSetting));
            if (examples.Count == 4) break;
        }
        LocationPreview = "Preview: " + string.Join(" · ", examples)
            + ". Blank names use the stable numeric coordinate.";
    }

    private static PhysicalAuditDimension Copy(PhysicalAuditDimension source) => new()
    {
        Id = source.Id, Number = source.Number, CustomName = source.CustomName,
        Active = source.Active, SortOrder = source.SortOrder
    };
}
