using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

public sealed partial class PhysicalAuditViewModel
{
    private sealed class NavigationState
    {
        public int? ActiveRunId { get; set; }
        public string AsOfDate { get; set; } = string.Empty;
        public string RunDateText { get; set; } = string.Empty;
        public string RunNote { get; set; } = string.Empty;
        public int SelectedTab { get; set; }
        public string SelectedFilter { get; set; } = "All";
        public bool ProblemsFirst { get; set; }
        public int PageSize { get; set; }
        public int HistoryPage { get; set; }
        public int ReportPage { get; set; }
        public DateTime? HistoryFromDate { get; set; }
        public DateTime? HistoryToDate { get; set; }
        public DateTime? ReportFromDate { get; set; }
        public DateTime? ReportToDate { get; set; }
        public string HistorySearch { get; set; } = string.Empty;
        public string ReportSearch { get; set; } = string.Empty;
        public int? SelectedCabinetId { get; set; }
        public int? SelectedLocationCabinetId { get; set; }
        public string CabinetSearch { get; set; } = string.Empty;
        public int? SelectedBinId { get; set; }
        public int? SelectedBinCabinetId { get; set; }
        public int SelectedBinRow { get; set; }
        public int SelectedBinColumn { get; set; }
        public int? MedicineProductId { get; set; }
        public int? MedicineBatchId { get; set; }
        public bool MedicineVisible { get; set; }
        public bool ShowRunDetail { get; set; }
        public int? SelectedRunId { get; set; }
        public string DetailOrigin { get; set; } = "Audit";
        public string BookQty { get; set; } = string.Empty;
        public string AssignmentNote { get; set; } = string.Empty;
        public string BatchSearch { get; set; } = string.Empty;
    }

    private NavigationState CaptureState() => new()
    {
        ActiveRunId = _activeRunId, AsOfDate = _asOfDate, RunDateText = _runDateText, RunNote = _runNote,
        SelectedTab = _selectedTab, SelectedFilter = _selectedFilter, ProblemsFirst = _problemsFirst,
        PageSize = _pageSize, HistoryPage = _historyPage, ReportPage = _reportPage,
        HistoryFromDate = _historyFromDate, HistoryToDate = _historyToDate,
        ReportFromDate = _reportFromDate, ReportToDate = _reportToDate,
        HistorySearch = _historySearchText, ReportSearch = _reportSearchText,
        SelectedCabinetId = _selectedCabinetId,
        SelectedLocationCabinetId = _selectedLocationCabinet?.Id,
        CabinetSearch = _cabinetSearchText,
        SelectedBinId = _selectedBin?.Id, SelectedBinCabinetId = _selectedBin?.CabinetId,
        SelectedBinRow = _selectedBin?.RowNumber ?? 0, SelectedBinColumn = _selectedBin?.ColumnNumber ?? 0,
        MedicineProductId = _medicineDetail?.ProductId, MedicineBatchId = _medicineDetail?.BatchId,
        MedicineVisible = _medicineDetail is not null, ShowRunDetail = _showRunDetail,
        SelectedRunId = _selectedRun?.Id, DetailOrigin = _detailOrigin,
        BookQty = _bookQtyText, AssignmentNote = _assignmentNote, BatchSearch = _batchSearchText
    };

    private void PushNavigation()
    {
        if (_restoring) return;
        _navigation.Add(CaptureState());
        OnPropertyChanged(nameof(CanGoBack));
    }

    private void Back()
    {
        if (_restoring || _navigation.Count == 0) return;
        var state = _navigation[^1];
        _navigation.RemoveAt(_navigation.Count - 1);
        _restoring = true;
        try
        {
            _selectedTab = state.SelectedTab;
            _selectedFilter = state.SelectedFilter;
            _problemsFirst = state.ProblemsFirst;
            _pageSize = state.PageSize;
            _historyPage = state.HistoryPage;
            _reportPage = state.ReportPage;
            _historyFromDate = state.HistoryFromDate;
            _historyToDate = state.HistoryToDate;
            _reportFromDate = state.ReportFromDate;
            _reportToDate = state.ReportToDate;
            _historySearchText = state.HistorySearch;
            _reportSearchText = state.ReportSearch;
            _selectedCabinetId = state.SelectedCabinetId;
            _cabinetSearchText = state.CabinetSearch;
            _detailOrigin = state.DetailOrigin;

            LoadBoardCore(state.ActiveRunId, state.AsOfDate);
            LoadCurrentRunCore();
            LoadHistoryCore();
            LoadReportsCore();
            LoadLayoutCore();
            _selectedLocationCabinet = state.SelectedLocationCabinetId is int locationId
                ? LocationCabinets.FirstOrDefault(cabinet => cabinet.Id == locationId)
                : null;
            OnPropertyChanged(nameof(SelectedLocationCabinet));
            ApplyCabinetChoices();
            _runDateText = state.RunDateText;
            _runNote = state.RunNote;
            _bookQtyText = state.BookQty;
            _assignmentNote = state.AssignmentNote;
            _batchSearchText = state.BatchSearch;

            _detailBoard = null;
            SelectedRun = null;
            _showRunDetail = false;
            DetailBins.Clear();
            if (state.ShowRunDetail && state.SelectedRunId is int runId)
                LoadRunDetailCore(runId, state.DetailOrigin,
                    state.SelectedBinCabinetId ?? state.SelectedCabinetId);

            SelectedBin = null;
            MedicineDetail = null;
            var source = _showRunDetail ? _detailBoard : _board;
            var bin = FindBin(source, state);
            if (bin is not null)
            {
                _binDetailVisible = true;
                SelectedBin = bin;
                PopulateCountRows(bin);
            }
            if (state.MedicineVisible && bin is not null)
            {
                var item = bin.Items.FirstOrDefault(row => row.ProductId == state.MedicineProductId
                    && row.BatchId == state.MedicineBatchId);
                if (item is not null) LoadMedicineCore(item, _showRunDetail ? state.SelectedRunId : null);
            }
            ApplyFilters();
        }
        finally
        {
            _restoring = false;
        }
        OnPropertyChanged(nameof(SelectedTab));
        OnPropertyChanged(nameof(SelectedFilter));
        OnPropertyChanged(nameof(ProblemsFirst));
        OnPropertyChanged(nameof(PageSize));
        OnPropertyChanged(nameof(RunDateText));
        OnPropertyChanged(nameof(RunNote));
        OnPropertyChanged(nameof(HistoryFromDate));
        OnPropertyChanged(nameof(HistoryToDate));
        OnPropertyChanged(nameof(ReportFromDate));
        OnPropertyChanged(nameof(ReportToDate));
        OnPropertyChanged(nameof(HistorySearchText));
        OnPropertyChanged(nameof(ReportSearchText));
        OnPropertyChanged(nameof(CabinetSearchText));
        OnPropertyChanged(nameof(BookQtyText));
        OnPropertyChanged(nameof(AssignmentNote));
        OnPropertyChanged(nameof(BatchSearchText));
        RaiseDetailProperties();
        SetStatus("Back: the previous tab, dates, filters and selection are restored.", false);
    }

    private static PhysicalAuditBin? FindBin(PhysicalAuditBoard? board, NavigationState state)
    {
        if (board is null) return null;
        return board.AllBins.FirstOrDefault(bin => state.SelectedBinId is > 0 && bin.Id == state.SelectedBinId)
            ?? board.AllBins.FirstOrDefault(bin => bin.CabinetId == state.SelectedBinCabinetId
                && bin.RowNumber == state.SelectedBinRow && bin.ColumnNumber == state.SelectedBinColumn);
    }

    private void OpenCabinet(PhysicalAuditCabinet? cabinet)
    {
        if (cabinet is null) return;
        PushNavigation();
        _selectedCabinetId = cabinet.Id;
        _selectedFilter = "All";
        _problemsFirst = true;
        _showRunDetail = false;
        SelectedRun = null;
        _detailBoard = null;
        DetailBins.Clear();
        SelectedBin = null;
        MedicineDetail = null;
        CountRows.Clear();
        SelectEditingCabinet(cabinet);
        ApplyFilters();
        OnPropertyChanged(nameof(SelectedFilter));
        OnPropertyChanged(nameof(ProblemsFirst));
        RaiseDetailProperties();
        SetStatus(cabinet.DisplayName + " opened with problem bins first. Use Back to restore the previous filter.", false);
    }

    private void ShowAllCabinets()
    {
        PushNavigation();
        _selectedCabinetId = null;
        _selectedFilter = "All";
        _problemsFirst = false;
        _showRunDetail = false;
        SelectedRun = null;
        _detailBoard = null;
        DetailBins.Clear();
        SelectedBin = null;
        MedicineDetail = null;
        CountRows.Clear();
        ApplyFilters();
        OnPropertyChanged(nameof(SelectedFilter));
        OnPropertyChanged(nameof(ProblemsFirst));
        RaiseDetailProperties();
    }

    private void OpenBin(PhysicalAuditBin? bin)
    {
        if (bin is null) return;
        PushNavigation();
        _detailOrigin = _selectedTab == 1 ? "Audit History" : _selectedTab == 2 ? "Reports" : "Audit";
        if (_selectedTab == 0)
        {
            _showRunDetail = false;
            SelectedRun = null;
            _detailBoard = null;
            DetailBins.Clear();
        }
        _selectedCabinetId = bin.CabinetId;
        _binDetailVisible = true;
        SelectedBin = bin;
        MedicineDetail = null;
        PopulateCountRows(bin);
        RaiseDetailProperties();
        BinSelectionChanged?.Invoke();
    }

    /// <summary>Single click only selects; it does not open or write a detail screen.</summary>
    public void SelectBin(PhysicalAuditBin? bin)
    {
        if (bin is null) return;
        _binDetailVisible = false;
        SelectedBin = bin;
        MedicineDetail = null;
        RaiseDetailProperties();
        BinSelectionChanged?.Invoke();
        SetStatus("Selected " + bin.FullLabel + ". Double-click to open its large details popup.", false);
    }

    /// <summary>Double click opens a modal details popup without replacing the cabinet map.</summary>
    public void OpenBinDetails(PhysicalAuditBin? bin)
    {
        if (bin is null) return;
        _selectedCabinetId = bin.CabinetId;
        _binDetailVisible = false;
        SelectedBin = bin;
        MedicineDetail = null;
        PopulateCountRows(bin);
        RaiseDetailProperties();
        BinSelectionChanged?.Invoke();
        BinStockEditor = new PhysicalAuditBinStockViewModel(_physicalAudit, _user, bin,
            _showRunDetail ? _selectedRun?.Id : null, _asOfDate);
        BinDetailsRequested?.Invoke(BinStockEditor);
    }

    private void OpenMedicine(PhysicalAuditItem? item)
    {
        if (item is null || _selectedBin is null) return;
        PushNavigation();
        LoadMedicineCore(item, _showRunDetail ? _selectedRun?.Id : null);
    }

    private void LoadMedicineCore(PhysicalAuditItem item, int? runId)
    {
        MedicineDetail = null;
        var result = _physicalAudit.MedicineDetail(_user, item.ProductId, item.BatchId, runId,
            _showRunDetail ? null : _asOfDate);
        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The medicine audit detail could not be read.", true);
            return;
        }
        MedicineDetail = result.Value;
        RaiseDetailProperties();
    }

    private void OpenHistory(PhysicalAuditRun? run)
    {
        if (run is null) return;
        PushNavigation();
        _selectedTab = 1;
        OnPropertyChanged(nameof(SelectedTab));
        OnPropertyChanged(nameof(EmptyHint));
        LoadRunDetailCore(run.Id, "Audit History");
    }

    private void OpenReport(PhysicalAuditReportRow? row)
    {
        if (row is null) return;
        PushNavigation();
        _selectedTab = 2;
        OnPropertyChanged(nameof(SelectedTab));
        OnPropertyChanged(nameof(EmptyHint));
        LoadRunDetailCore(row.RunId, "Reports", row.CabinetId,
            string.Equals(row.Scope, "Bin", StringComparison.OrdinalIgnoreCase) ? row.BinId : null);
    }

    private void LoadRunDetailCore(int runId, string origin, int? cabinetId = null, int? binId = null)
    {
        var result = _physicalAudit.LoadBoard(_user, runId);
        if (!result.Ok || result.Value is null || result.Value.Run is null)
        {
            SetStatus(result.Error ?? "That audit run could not be opened.", true);
            return;
        }
        _detailBoard = result.Value;
        SelectedRun = _detailBoard.Run;
        _showRunDetail = true;
        _detailOrigin = origin;
        _selectedCabinetId = cabinetId;
        DetailBins.Clear();
        foreach (var bin in _detailBoard.AllBins.OrderBy(bin => bin.CabinetName)
                     .ThenBy(bin => bin.RowNumber).ThenBy(bin => bin.ColumnNumber))
        {
            if (cabinetId is null || bin.CabinetId == cabinetId) DetailBins.Add(bin);
        }
        SelectedBin = null;
        MedicineDetail = null;
        CountRows.Clear();
        if (binId is int selectedBinId)
        {
            var selected = _detailBoard.AllBins.FirstOrDefault(bin => bin.Id == selectedBinId);
            if (selected is null)
            {
                RaiseDetailProperties();
                SetStatus("The selected bin is not in this historical run.", true);
                return;
            }
            _selectedCabinetId = selected.CabinetId;
            _binDetailVisible = true;
            SelectedBin = selected;
            PopulateCountRows(selected);
        }
        RaiseDetailProperties();
        SetStatus("Opened " + origin + " record " + SelectedRun.Code + " · " + SelectedRun.DateLabel
            + ". This is the selected historical date, not today's data.", false);
    }

    private void ApplyFilters()
    {
        Cabinets.Clear();
        IEnumerable<PhysicalAuditCabinet> source = _board.Cabinets;
        if (_selectedCabinetId is int id) source = source.Where(cabinet => cabinet.Id == id);
        var projected = source.Select(cabinet => new PhysicalAuditCabinet
        {
            Id = cabinet.Id, Name = cabinet.Name, SortOrder = cabinet.SortOrder, Active = cabinet.Active,
            Rows = cabinet.Rows, Columns = cabinet.Columns,
            Bins = cabinet.Bins.Where(MatchesFilter).ToList()
        }).ToList();
        foreach (var cabinet in projected)
            cabinet.Bins = OrderBins(cabinet, cabinet.Bins);
        if (_problemsFirst)
        {
            foreach (var cabinet in projected)
                cabinet.Bins = cabinet.Bins.OrderByDescending(bin => (int)bin.Severity)
                    .ThenByDescending(bin => bin.ProblemItemCount)
                    .ThenBy(bin => DisplayIndex(cabinet.Rows, bin.RowNumber))
                    .ThenBy(bin => DisplayIndex(cabinet.Columns, bin.ColumnNumber)).ToList();
            projected = projected.OrderByDescending(cabinet => cabinet.Bins.Count == 0
                    ? PhysicalAuditSeverity.None : cabinet.Bins.Max(bin => bin.Severity))
                .ThenByDescending(cabinet => cabinet.Bins.Sum(bin => bin.ProblemItemCount))
                .ThenBy(cabinet => cabinet.SortOrder).ThenBy(cabinet => cabinet.Id).ToList();
        }
        foreach (var cabinet in projected) Cabinets.Add(cabinet);
        BoardChanged?.Invoke();
        OnPropertyChanged(nameof(Breadcrumb));
        OnPropertyChanged(nameof(EmptyHint));
    }

    private static List<PhysicalAuditBin> OrderBins(PhysicalAuditCabinet cabinet,
        IEnumerable<PhysicalAuditBin> bins) => bins
        .OrderBy(bin => DisplayIndex(cabinet.Rows, bin.RowNumber))
        .ThenBy(bin => DisplayIndex(cabinet.Columns, bin.ColumnNumber))
        .ToList();

    private static int DisplayIndex(IReadOnlyList<PhysicalAuditDimension> dimensions, int number)
    {
        for (var index = 0; index < dimensions.Count; index++)
            if (dimensions[index].Number == number) return index;
        return int.MaxValue;
    }

    private bool MatchesFilter(PhysicalAuditBin bin) => _selectedFilter switch
    {
        "Expired" => bin.ExpiredCount > 0,
        "Near Expiry" => bin.NearExpiryCount > 0,
        "Shortage" => bin.ShortageCount > 0,
        "Excess" => bin.ExcessCount > 0,
        "Pending" => !bin.Checked || bin.PendingCount > 0,
        _ => true
    };

    private void SelectEditingCabinet(PhysicalAuditCabinet cabinet)
    {
        _selectedLocationCabinet = LocationCabinets.FirstOrDefault(item => item.Id == cabinet.Id) ?? cabinet;
        OnPropertyChanged(nameof(SelectedLocationCabinet));
        ApplyCabinetChoices();
    }

    private void NewCabinet()
    {
        if (!CanEditLayout) { SetStatus("Only the owner can add cabinets.", true); return; }
        if (_currentRun is not null) { SetStatus(PhysicalAuditService.OpenAuditLayoutMessage, true); return; }
        CabinetEditor = new PhysicalAuditCabinetEditorViewModel(_physicalAudit, _user);
        CabinetEditorRequested?.Invoke(CabinetEditor);
        SetStatus("Add Cabinet opened. The initial grid is saved only when you press Save cabinet.", false);
    }

    private void StartRun()
    {
        var result = _physicalAudit.StartRun(_user, new PhysicalAuditRunInput
        {
            RunDate = _runDateText, Note = _runNote
        });
        if (!result.Ok || result.Value is null) { SetStatus(result.Error ?? "The audit run could not be started.", true); return; }
        _currentRun = result.Value;
        _runDateText = result.Value.RunDate;
        ReloadAfterWrite();
        SetStatus("Started " + result.Value.Code + " for " + result.Value.DateLabel + ".", false);
    }

    private void CompleteRun()
    {
        if (_currentRun is null) { SetStatus("There is no open run to complete.", true); return; }
        var result = _physicalAudit.CompleteRun(_user, _currentRun.Id);
        if (!result.Ok) { SetStatus(result.Error ?? "The run could not be completed.", true); return; }
        ReloadAfterWrite();
        SetStatus("Audit run completed. Its snapshots remain available in History and Reports.", false);
    }
}
