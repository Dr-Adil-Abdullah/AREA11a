using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;

namespace Area11.Desktop.ViewModels;

public sealed partial class PhysicalAuditViewModel
{
    private PhysicalAuditCabinet? _selectedLocationCabinet;

    public ObservableCollection<PhysicalAuditCabinet> LocationCabinets { get; } = new();

    public RelayCommand EditLocationNamesCommand { get; private set; } = null!;
    public RelayCommand EditCabinetCommand { get; private set; } = null!;
    public RelayCommand<PhysicalAuditBin> RenameBinCommand { get; private set; } = null!;

    public PhysicalAuditCabinet? SelectedLocationCabinet
    {
        get => _selectedLocationCabinet;
        set
        {
            if (!SetProperty(ref _selectedLocationCabinet, value)) return;
            // The editor selector is independent of the board filter. A removed cabinet is
            // therefore a restoration choice, not an implicit change to the visible board.
            if (!_restoring)
            {
                ApplyCabinetChoices();
                RaiseDetailProperties();
            }
        }
    }

    private void InitializeLocationNameCommands()
    {
        EditLocationNamesCommand = new RelayCommand(EditLocationNames);
        EditCabinetCommand = new RelayCommand(EditCabinet);
        RenameBinCommand = new RelayCommand<PhysicalAuditBin>(RenameBinForContext);
    }

    private void LoadLocationCabinets(IReadOnlyList<PhysicalAuditCabinet> cabinets)
    {
        LocationCabinets.Clear();
        foreach (var cabinet in cabinets) LocationCabinets.Add(cabinet);
        // Keep the editor's own choice across reloads. The board selection is only a fallback
        // when no editor choice exists; it must not overwrite a different editor choice.
        var selectedId = _selectedLocationCabinet?.Id ?? _selectedCabinetId;
        _selectedLocationCabinet = LocationCabinets.FirstOrDefault(cabinet => cabinet.Id == selectedId)
            ?? LocationCabinets.FirstOrDefault(cabinet => cabinet.Active)
            ?? LocationCabinets.FirstOrDefault();
        // Do not turn the editor's default choice into a board filter.
        OnPropertyChanged(nameof(SelectedLocationCabinet));
        ApplyCabinetChoices();
    }

    private void EditLocationNames()
    {
        if (!CanEditLayout) { SetStatus("Only the owner can change layout and names.", true); return; }
        if (_currentRun is not null) { SetStatus(PhysicalAuditService.OpenAuditLayoutMessage, true); return; }
        if (LocationCabinets.Count == 0)
        {
            SetStatus("Create a cabinet first, then use Edit Columns & Rows.", true);
            return;
        }
        var cabinet = SelectedLocationCabinet?.Active == true ? SelectedLocationCabinet
            : LocationCabinets.FirstOrDefault(item => item.Active);
        if (cabinet is null)
        {
            SetStatus("Restore a removed cabinet before editing its rows and columns.", true);
            return;
        }
        _selectedLocationCabinet = cabinet;
        OnPropertyChanged(nameof(SelectedLocationCabinet));
        ApplyCabinetChoices();
        LocationEditor = new PhysicalAuditLocationEditorViewModel(_physicalAudit, _user, cabinet.Id);
        LocationEditorRequested?.Invoke(LocationEditor);
        SetStatus("Edit Columns & Rows opened for " + cabinet.DisplayName + ". Save or Cancel returns to this cabinet.", false);
    }

    private void EditCabinet()
    {
        if (!CanEditLayout) { SetStatus("Only the owner can change cabinets.", true); return; }
        if (_currentRun is not null) { SetStatus(PhysicalAuditService.OpenAuditLayoutMessage, true); return; }
        var cabinet = SelectedLocationCabinet
            ?? LocationCabinets.FirstOrDefault(item => item.Active)
            ?? LocationCabinets.FirstOrDefault();
        if (cabinet is null)
        {
            SetStatus("Create a cabinet first, then use Cabinet Settings.", true);
            return;
        }
        _selectedLocationCabinet = cabinet;
        OnPropertyChanged(nameof(SelectedLocationCabinet));
        ApplyCabinetChoices();
        CabinetEditor = new PhysicalAuditCabinetEditorViewModel(_physicalAudit, _user, cabinet.Id);
        CabinetEditorRequested?.Invoke(CabinetEditor);
        SetStatus("Cabinet Settings opened for " + cabinet.DisplayName + (cabinet.Active ? "." : " (removed). Restore it there."), false);
    }

    private void RenameBinForContext(PhysicalAuditBin? bin)
    {
        if (bin is null) return;
        if (!CanEditLayout) { SetStatus("Only the owner can rename a bin.", true); return; }
        if (_currentRun is not null) { SetStatus(PhysicalAuditService.OpenAuditLayoutMessage, true); return; }
        if (_showRunDetail)
        {
            SetStatus("Historical runs are read-only. Open the current board before renaming a bin.", true);
            return;
        }

        // A blank cell is transient until first use. Rename is a write, so materialize that exact
        // active cell first and reopen the popup with the persisted identity.
        if (!bin.IsPersistent)
        {
            var prepared = _physicalAudit.EnsureBin(_user, bin.CabinetId, bin.RowNumber, bin.ColumnNumber);
            if (!prepared.Ok)
            {
                SetStatus(prepared.Error ?? "The bin could not be prepared.", true);
                return;
            }
            ReloadAfterWrite();
            bin = _board.AllBins.FirstOrDefault(item => item.CabinetId == bin.CabinetId
                    && item.RowNumber == bin.RowNumber && item.ColumnNumber == bin.ColumnNumber);
            if (bin is null || !bin.IsPersistent)
            {
                SetStatus("The bin was saved but could not be reloaded. Refresh before renaming it.", true);
                return;
            }
        }

        OpenBin(bin);
        RenameBinEditor = new RenameBinViewModel(_physicalAudit, _user, bin);
        RenameBinRequested?.Invoke(RenameBinEditor);
        SetStatus("Rename Bin popup opened for " + bin.FullLabel + ".", false);
    }
}
