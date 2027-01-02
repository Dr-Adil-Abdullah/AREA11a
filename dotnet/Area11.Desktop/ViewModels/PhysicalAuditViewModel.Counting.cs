using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>Editable count row; the stored item remains the identity behind the text input.</summary>
public sealed class PhysicalAuditCountRow : ObservableObject
{
    private string _countedText;
    private string _note;

    public PhysicalAuditCountRow(PhysicalAuditItem item)
    {
        Item = item;
        _countedText = item.CountedQtyBase?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty;
        _note = item.Note ?? string.Empty;
    }

    public PhysicalAuditItem Item { get; }
    public int LocationId => Item.LocationId;
    public int ProductId => Item.ProductId;
    public int BatchId => Item.BatchId;
    public string ProductName => Item.ProductName;
    public string BatchNo => Item.BatchNo;
    public string? ExpiryDate => Item.ExpiryDate;
    public string BookLabel => Item.AssignedQtyBase.ToString("0.##", CultureInfo.InvariantCulture);

    public string CountedText
    {
        get => _countedText;
        set
        {
            if (SetProperty(ref _countedText, value)) OnPropertyChanged(nameof(VarianceLabel));
        }
    }

    public string Note { get => _note; set => SetProperty(ref _note, value); }

    public string VarianceLabel
    {
        get
        {
            if (string.IsNullOrWhiteSpace(CountedText)) return "—";
            if (!PhysicalAuditViewModel.TryParseQuantity(CountedText, out var counted, out _)) return "Check number";
            var variance = counted - Item.BookQtyBase;
            return (variance > 0 ? "+" : string.Empty) + variance.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}

public sealed partial class PhysicalAuditViewModel
{
    private void PopulateCountRows(PhysicalAuditBin bin)
    {
        CountRows.Clear();
        foreach (var item in bin.Items.OrderBy(IssueRank).ThenBy(item => item.ProductName).ThenBy(item => item.BatchNo))
            CountRows.Add(new PhysicalAuditCountRow(item));
    }

    private static int IssueRank(PhysicalAuditItem item)
    {
        if (item.HasIssue("Expired")) return 0;
        if (item.HasIssue("Near Expiry")) return 1;
        if (item.HasIssue("Shortage")) return 2;
        if (item.HasIssue("Excess")) return 3;
        return 4;
    }

    private void ReloadAfterWrite(int? binId = null)
    {
        var previous = _selectedBin;
        LoadCurrentRunCore();
        var boardDate = _activeRunId is null ? _currentRun?.RunDate ?? _asOfDate : _asOfDate;
        LoadBoardCore(_activeRunId, boardDate);
        LoadHistoryCore();
        LoadReportsCore();
        LoadLayoutCore();
        var restored = previous is null ? null : _board.AllBins.FirstOrDefault(bin =>
            binId is > 0 && bin.Id == binId)
            ?? (previous is null ? null : _board.AllBins.FirstOrDefault(bin =>
                bin.CabinetId == previous.CabinetId && bin.RowNumber == previous.RowNumber
                && bin.ColumnNumber == previous.ColumnNumber));
        SelectedBin = restored;
        MedicineDetail = null;
        if (restored is not null) PopulateCountRows(restored);
        ApplyFilters();
        RaiseDetailProperties();
        BinSelectionChanged?.Invoke();
    }

    private bool EnsureSelectedBin(out PhysicalAuditBin bin)
    {
        bin = _selectedBin ?? throw new InvalidOperationException("No bin is selected.");
        if (bin.IsPersistent) return true;
        var result = _physicalAudit.EnsureBin(_user, bin.CabinetId, bin.RowNumber, bin.ColumnNumber);
        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The bin could not be prepared.", true);
            return false;
        }
        ReloadAfterWrite();
        var persisted = _selectedBin;
        if (persisted is null || !persisted.IsPersistent)
        {
            SetStatus("The bin was saved but could not be reloaded. Refresh before writing again.", true);
            return false;
        }
        bin = persisted;
        return true;
    }

    private void SaveCounts()
    {
        if (_selectedBin is null) { SetStatus("Open a bin first.", true); return; }
        if (!CanEditCurrentBin) { SetStatus("Historical runs are read-only. Open a new run to count again.", true); return; }
        if (!EnsureSelectedBin(out var bin)) return;
        var inputs = new List<PhysicalAuditCountInput>();
        foreach (var row in CountRows)
        {
            double? counted = null;
            if (!string.IsNullOrWhiteSpace(row.CountedText))
            {
                if (!TryParseQuantity(row.CountedText, out var quantity, out var error))
                { SetStatus(row.ProductName + ": " + error, true); return; }
                counted = quantity;
            }
            inputs.Add(new PhysicalAuditCountInput
            {
                LocationId = row.LocationId, CountedQtyBase = counted, Note = row.Note
            });
        }
        var result = _physicalAudit.SaveBinCounts(_user, bin.Id, inputs,
            runId: _currentRun?.Id, runDate: _currentRun is null ? _runDateText : null);
        if (!result.Ok) { SetStatus(result.Error ?? "The counts could not be saved.", true); return; }
        ReloadAfterWrite(bin.Id);
        SetStatus("Counts saved for " + bin.FullLabel + ". Stock was not adjusted; the run snapshot was saved.", false);
    }

    private void ToggleChecked()
    {
        if (_selectedBin is null) { SetStatus("Open a bin first.", true); return; }
        if (!CanEditCurrentBin) { SetStatus("Historical runs are read-only.", true); return; }
        if (!EnsureSelectedBin(out var bin)) return;
        var checkedNow = !bin.Checked;
        var result = _physicalAudit.SetBinChecked(_user, bin.Id, checkedNow,
            runId: _currentRun?.Id, runDate: _currentRun is null ? _runDateText : null);
        if (!result.Ok) { SetStatus(result.Error ?? "The bin tick could not be saved.", true); return; }
        ReloadAfterWrite(bin.Id);
        SetStatus((checkedNow ? "Bin checked. " : "Bin unchecked. ") + bin.FullLabel, false);
    }

    private void SearchBatches()
    {
        var result = _physicalAudit.BatchChoices(_user, _batchSearchText);
        if (!result.Ok || result.Value is null) { SetStatus(result.Error ?? "The batch picker could not be read.", true); return; }
        BatchChoices.Clear();
        foreach (var batch in result.Value) BatchChoices.Add(batch);
        SelectedBatch = null;
        SetStatus(BatchChoices.Count == 0 ? "No active batch matches." : BatchChoices.Count + " active batch(es) found.", false);
    }

    private void AssignStock()
    {
        if (!CanAssign) { SetStatus("Historical runs are read-only.", true); return; }
        if (_selectedBin is null || SelectedBatch is null) { SetStatus("Open a bin and choose a batch first.", true); return; }
        if (!EnsureSelectedBin(out var bin)) return;
        double? book = null;
        var parsed = 0d;
        var error = string.Empty;
        if (!string.IsNullOrWhiteSpace(_bookQtyText)
            && !TryParseQuantity(_bookQtyText, out parsed, out error))
        { SetStatus("Assigned quantity: " + error, true); return; }
        else if (!string.IsNullOrWhiteSpace(_bookQtyText)) book = parsed;
        var assignedProductName = SelectedBatch.ProductName;
        var result = _physicalAudit.AssignStock(_user, new PhysicalAuditLocationInput
        {
            BinId = bin.Id, BatchId = SelectedBatch.BatchId, AssignedQtyBase = book, Note = _assignmentNote
        });
        if (!result.Ok) { SetStatus(result.Error ?? "The batch could not be assigned.", true); return; }
        _bookQtyText = string.Empty;
        _assignmentNote = string.Empty;
        SelectedBatch = null;
        OnPropertyChanged(nameof(BookQtyText));
        OnPropertyChanged(nameof(AssignmentNote));
        ReloadAfterWrite(bin.Id);
        SetStatus(assignedProductName + " assigned to " + bin.FullLabel
            + ". Total Stock is unchanged; quantity moved from Unassigned to this bin.", false);
    }

    internal static bool TryParseQuantity(string? text, out double value, out string error)
    {
        value = 0d;
        error = string.Empty;
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && !double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
        {
            error = "write a real number.";
            return false;
        }
        if (!double.IsFinite(value) || value < 0)
        {
            error = "quantity must be zero or more.";
            return false;
        }
        return true;
    }
}
