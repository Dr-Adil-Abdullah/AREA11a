using System.Collections.ObjectModel;
using Area11.Core.Models;

namespace Area11.Desktop.ViewModels;

public sealed partial class PhysicalAuditViewModel
{
    private string _binCustomName = string.Empty;
    private string _binNameReason = string.Empty;
    private string _binDocumentReference = string.Empty;
    private string _locationNameReason = string.Empty;
    private string _locationDocumentReference = string.Empty;

    public ObservableCollection<PhysicalAuditDimension> LocationRows { get; } = new();
    public ObservableCollection<PhysicalAuditDimension> LocationColumns { get; } = new();
    public ObservableCollection<PhysicalAuditLocationHistory> LocationHistoryRows { get; } = new();

    public RelayCommand SaveLocationNamesCommand { get; private set; } = null!;
    public RelayCommand SaveBinNameCommand { get; private set; } = null!;
    public RelayCommand ClearBinNameCommand { get; private set; } = null!;

    public string BinCustomName
    {
        get => _binCustomName;
        set => SetProperty(ref _binCustomName, value);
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
        SaveLocationNamesCommand = new RelayCommand(SaveLocationNames);
        SaveBinNameCommand = new RelayCommand(RenameSelectedBin);
        ClearBinNameCommand = new RelayCommand(ClearSelectedBinName);
    }

    private void PopulateBinName()
    {
        BinCustomName = _selectedBin?.CustomName ?? string.Empty;
        LoadLocationHistoryCore();
    }

    private void RefreshLocationNameEditor()
    {
        LocationRows.Clear();
        LocationColumns.Clear();
        if (_selectedCabinetId is not int id) return;
        var result = _physicalAudit.Layout(_user);
        var cabinet = result.Ok ? result.Value?.FirstOrDefault(item => item.Id == id) : null;
        if (cabinet is null) return;
        foreach (var row in cabinet.Rows) LocationRows.Add(row);
        foreach (var column in cabinet.Columns) LocationColumns.Add(column);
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
        if (_selectedCabinetId is not int id) { SetStatus("Open a cabinet first.", true); return; }
        var result = _physicalAudit.SaveLocationNames(_user, new PhysicalAuditLocationNameInput
        {
            CabinetId = id,
            Rows = LocationRows.ToList(),
            Columns = LocationColumns.ToList(),
            Reason = LocationNameReason,
            DocumentReference = LocationDocumentReference
        });
        if (!result.Ok) { SetStatus(result.Error ?? "The location names could not be saved.", true); return; }
        ReloadAfterWrite(_selectedBin?.Id);
        RefreshLocationNameEditor();
        LocationNameReason = string.Empty;
        LocationDocumentReference = string.Empty;
        SetStatus("Row and column names saved. Skipped numbers and bin ids were retained.", false);
    }

    private void RenameSelectedBin()
    {
        if (!CanEditLayout) { SetStatus("Only the owner can rename bins.", true); return; }
        if (_selectedBin is null) { SetStatus("Open a bin first.", true); return; }
        var binId = _selectedBin.Id;
        var result = _physicalAudit.RenameBin(_user, binId, BinCustomName, BinNameReason, BinDocumentReference);
        if (!result.Ok) { SetStatus(result.Error ?? "The bin name could not be changed.", true); return; }
        ReloadAfterWrite(binId);
        BinNameReason = string.Empty;
        BinDocumentReference = string.Empty;
        SetStatus(BinCustomName.Trim().Length == 0
            ? "Custom name cleared. The automatic Column-first/Row-first label was restored; bin identity and history were retained."
            : "Bin renamed without changing its identity or old audit labels.", false);
    }

    private void ClearSelectedBinName()
    {
        BinCustomName = string.Empty;
        RenameSelectedBin();
    }
}
