using System.Collections.ObjectModel;
using System.ComponentModel;
using Area11.Core.Models;

namespace Area11.Desktop.ViewModels;

public sealed partial class PhysicalAuditViewModel
{
    private string _binCustomName = string.Empty;
    private string _binNameReason = string.Empty;
    private string _binDocumentReference = string.Empty;
    private string _locationNameReason = string.Empty;
    private string _locationDocumentReference = string.Empty;
    private PhysicalAuditCabinet? _selectedLocationCabinet;
    private bool _locationNameEditorVisible = true;
    private string _locationPreview = "Choose a cabinet to preview its bin names.";
    private string _binPreview = "Open a bin to rename it or choose Clear to Auto.";

    public ObservableCollection<PhysicalAuditDimension> LocationRows { get; } = new();
    public ObservableCollection<PhysicalAuditDimension> LocationColumns { get; } = new();
    public ObservableCollection<PhysicalAuditCabinet> LocationCabinets { get; } = new();
    public ObservableCollection<PhysicalAuditLocationHistory> LocationHistoryRows { get; } = new();

    public RelayCommand EditLocationNamesCommand { get; private set; } = null!;
    public RelayCommand SaveLocationNamesCommand { get; private set; } = null!;
    public RelayCommand SaveBinNameCommand { get; private set; } = null!;
    public RelayCommand ClearBinNameCommand { get; private set; } = null!;
    public RelayCommand<PhysicalAuditBin> RenameBinCommand { get; private set; } = null!;
    public RelayCommand<PhysicalAuditBin> ClearBinNameForBinCommand { get; private set; } = null!;

    public bool IsLocationNameEditorVisible
    {
        get => _locationNameEditorVisible;
        private set => SetProperty(ref _locationNameEditorVisible, value);
    }

    public PhysicalAuditCabinet? SelectedLocationCabinet
    {
        get => _selectedLocationCabinet;
        set
        {
            if (!SetProperty(ref _selectedLocationCabinet, value)) return;
            IsLocationNameEditorVisible = true;
            RefreshLocationNameEditor();
        }
    }

    public string LocationPreview
    {
        get => _locationPreview;
        private set => SetProperty(ref _locationPreview, value);
    }

    public string BinPreview
    {
        get => _binPreview;
        private set => SetProperty(ref _binPreview, value);
    }

    public string BinCustomName
    {
        get => _binCustomName;
        set
        {
            if (SetProperty(ref _binCustomName, value)) UpdateBinPreview();
        }
    }

    public string BinNameReason
    {
        get => _binNameReason;
        set => SetProperty(ref _binNameReason, value);
    }

    public string BinDocumentReference
    {
        get => _binDocumentReference;
        set => SetProperty(ref _binDocumentReference, value);
    }

    public string LocationNameReason
    {
        get => _locationNameReason;
        set => SetProperty(ref _locationNameReason, value);
    }

    public string LocationDocumentReference
    {
        get => _locationDocumentReference;
        set => SetProperty(ref _locationDocumentReference, value);
    }

    private void InitializeLocationNameCommands()
    {
        EditLocationNamesCommand = new RelayCommand(EditLocationNames);
        SaveLocationNamesCommand = new RelayCommand(SaveLocationNames);
        SaveBinNameCommand = new RelayCommand(RenameSelectedBin);
        ClearBinNameCommand = new RelayCommand(ClearSelectedBinName);
        RenameBinCommand = new RelayCommand<PhysicalAuditBin>(RenameBinForContext);
        ClearBinNameForBinCommand = new RelayCommand<PhysicalAuditBin>(ClearBinNameForBin);
    }

    private void PopulateBinName()
    {
        BinCustomName = _selectedBin?.CustomName ?? string.Empty;
        UpdateBinPreview();
        LoadLocationHistoryCore();
    }

    private void LoadLocationCabinets(IReadOnlyList<PhysicalAuditCabinet> cabinets)
    {
        LocationCabinets.Clear();
        foreach (var cabinet in cabinets) LocationCabinets.Add(cabinet);
        var selectedId = _selectedLocationCabinet?.Id ?? _selectedCabinetId;
        _selectedLocationCabinet = LocationCabinets.FirstOrDefault(cabinet => cabinet.Id == selectedId)
            ?? LocationCabinets.FirstOrDefault(cabinet => cabinet.Active)
            ?? LocationCabinets.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedLocationCabinet));
        RefreshLocationNameEditor();
    }

    private void RefreshLocationNameEditor()
    {
        LocationRows.Clear();
        LocationColumns.Clear();
        var id = _selectedLocationCabinet?.Id ?? _selectedCabinetId;
        if (id is not int cabinetId)
        {
            UpdateLocationPreview();
            return;
        }
        var cabinet = LocationCabinets.FirstOrDefault(item => item.Id == cabinetId)
            ?? (_selectedLocationCabinet?.Id == cabinetId ? _selectedLocationCabinet : null);
        if (cabinet is null)
        {
            var result = _physicalAudit.Layout(_user);
            cabinet = result.Ok ? result.Value?.FirstOrDefault(item => item.Id == cabinetId) : null;
        }
        if (cabinet is null)
        {
            UpdateLocationPreview();
            return;
        }
        foreach (var row in cabinet.Rows)
        {
            row.PropertyChanged += OnLocationDimensionChanged;
            LocationRows.Add(row);
        }
        foreach (var column in cabinet.Columns)
        {
            column.PropertyChanged += OnLocationDimensionChanged;
            LocationColumns.Add(column);
        }
        UpdateLocationPreview();
    }

    private void OnLocationDimensionChanged(object? sender, PropertyChangedEventArgs e) => UpdateLocationPreview();

    private void UpdateLocationPreview()
    {
        var rows = LocationRows.Where(row => row.Active).ToList();
        var columns = LocationColumns.Where(column => column.Active).ToList();
        if (rows.Count == 0 || columns.Count == 0)
        {
            LocationPreview = "Choose a cabinet with at least one active row and column.";
            return;
        }
        var examples = new List<string>();
        foreach (var row in rows.Take(2))
        foreach (var column in columns.Take(2))
        {
            examples.Add(PhysicalAuditLocationLabels.Build(row.Number, column.Number,
                row.CustomName, column.CustomName, null, _physicalAudit.LocationNameOrderSetting));
            if (examples.Count == 4) break;
        }
        LocationPreview = "Preview: " + string.Join(" · ", examples)
            + ". Blank names use numbers; a custom bin name replaces the whole bin label.";
    }

    private void UpdateBinPreview()
    {
        if (_selectedBin is not { } bin)
        {
            BinPreview = "Open a bin to rename it or choose Clear to Auto.";
            return;
        }
        var label = PhysicalAuditLocationLabels.Build(bin.RowNumber, bin.ColumnNumber,
            bin.RowName, bin.ColumnName, BinCustomName, _physicalAudit.LocationNameOrderSetting);
        BinPreview = "Bin preview: " + PhysicalAuditLocationLabels.FullLabel(bin.CabinetName, label)
            + (string.IsNullOrWhiteSpace(BinCustomName) ? " (automatic)" : " (custom name)");
    }

    private void EditLocationNames()
    {
        if (!CanEditLayout) { SetStatus("Only the owner can change row and column names.", true); return; }
        if (LocationCabinets.Count == 0)
        {
            SetStatus("Create a cabinet first, then use Edit Column / Row Names.", true);
            return;
        }
        var cabinet = SelectedLocationCabinet
            ?? LocationCabinets.FirstOrDefault(item => item.Active)
            ?? LocationCabinets[0];
        SelectedLocationCabinet = cabinet;
        IsLocationNameEditorVisible = true;
        _selectedCabinetId = cabinet.Id;
        PopulateLayout(cabinet);
        SetStatus("Choose a cabinet. Type names beside each row and column, check the preview, then Save row / column names.", false);
    }

    private void LoadLocationHistoryCore()
    {
        LocationHistoryRows.Clear();
        if (_selectedBin is null || _showRunDetail) return;
        var result = _physicalAudit.LocationHistory(_user, _selectedBin.Id);
        if (!result.Ok || result.Value is null) return;
        foreach (var row in result.Value) LocationHistoryRows.Add(row);
    }

    private void SaveLocationNames()
    {
        if (!CanEditLayout) { SetStatus("Only the owner can change row and column names.", true); return; }
        var id = SelectedLocationCabinet?.Id ?? _selectedCabinetId;
        if (id is not int cabinetId) { SetStatus("Choose a cabinet first.", true); return; }
        var result = _physicalAudit.SaveLocationNames(_user, new PhysicalAuditLocationNameInput
        {
            CabinetId = cabinetId,
            Rows = LocationRows.ToList(),
            Columns = LocationColumns.ToList(),
            Reason = LocationNameReason,
            DocumentReference = LocationDocumentReference
        });
        if (!result.Ok) { SetStatus(result.Error ?? "The location names could not be saved.", true); return; }
        ReloadAfterWrite(_selectedBin?.Id);
        var savedCabinet = LocationCabinets.FirstOrDefault(item => item.Id == cabinetId);
        if (savedCabinet is not null) SelectedLocationCabinet = savedCabinet;
        LocationNameReason = string.Empty;
        LocationDocumentReference = string.Empty;
        SetStatus("Row and column names saved. Skipped numbers and bin ids were retained.", false);
    }

    private void RenameSelectedBin()
    {
        if (!CanEditLayout) { SetStatus("Only the owner can rename bins.", true); return; }
        if (_selectedBin is null) { SetStatus("Open a bin first.", true); return; }
        var binId = _selectedBin.Id;
        var customName = BinCustomName;
        var result = _physicalAudit.RenameBin(_user, binId, customName, BinNameReason, BinDocumentReference);
        if (!result.Ok) { SetStatus(result.Error ?? "The bin name could not be changed.", true); return; }
        ReloadAfterWrite(binId);
        BinNameReason = string.Empty;
        BinDocumentReference = string.Empty;
        SetStatus(customName.Trim().Length == 0
            ? "Custom name cleared. The automatic label was restored; bin identity and history were retained."
            : "Bin renamed without changing its identity or old audit labels.", false);
    }

    private void ClearSelectedBinName()
    {
        BinCustomName = string.Empty;
        RenameSelectedBin();
    }

    private void RenameBinForContext(PhysicalAuditBin? bin)
    {
        if (bin is null) return;
        OpenBin(bin);
        SetStatus("Type the custom bin name below, then press Rename Bin. Clear to Auto removes only the custom name.", false);
    }

    private void ClearBinNameForBin(PhysicalAuditBin? bin)
    {
        if (bin is null) return;
        OpenBin(bin);
        BinCustomName = string.Empty;
        ClearSelectedBinName();
    }
}
