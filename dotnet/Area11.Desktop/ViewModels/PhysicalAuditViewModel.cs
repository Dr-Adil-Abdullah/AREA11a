using System.Collections.ObjectModel;
using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>The three-tab physical audit area. The old black-box Audit page is a separate route.</summary>
public sealed partial class PhysicalAuditViewModel : ObservableObject, IEmptyPage
{
    private readonly PhysicalAuditService _physicalAudit;
    private readonly User _user;
    private readonly List<NavigationState> _navigation = new();

    private PhysicalAuditBoard _board = new();
    private PhysicalAuditBoard? _detailBoard;
    private PhysicalAuditRun? _currentRun;
    private PhysicalAuditRun? _selectedRun;
    private PhysicalAuditBin? _selectedBin;
    private PhysicalAuditMedicineDetail? _medicineDetail;
    private PhysicalAuditItem? _selectedBatch;
    private int? _selectedCabinetId;
    private string _detailOrigin = "Audit";
    private bool _showRunDetail;
    private bool _binDetailVisible;
    private bool _restoring;
    private bool _loading;
    private bool _boardLoaded;
    private bool _historyLoaded;
    private bool _reportLoaded;
    private string _asOfDate = Clock.Today();
    private int? _activeRunId;

    private string _selectedFilter = "All";
    private bool _problemsFirst;
    private int _selectedTab;
    private int _pageSize = 100;
    private int _historyPage = 1;
    private int _reportPage = 1;
    private int _historyTotal;
    private int _reportTotal;
    private int _historyPageCount;
    private int _reportPageCount;

    private string _statusText = string.Empty;
    private bool _isStatusError;
    private string _runDateText = Clock.Today();
    private string _runNote = string.Empty;
    private string _bookQtyText = string.Empty;
    private string _assignmentNote = string.Empty;
    private string _batchSearchText = string.Empty;
    private string _cabinetSearchText = string.Empty;
    private string _historySearchText = string.Empty;
    private string _reportSearchText = string.Empty;
    private DateTime? _historyFromDate;
    private DateTime? _historyToDate;
    private DateTime? _reportFromDate;
    private DateTime? _reportToDate;

    public PhysicalAuditViewModel(AppServices services, User user)
        : this(services?.PhysicalAudit ?? throw new ArgumentNullException(nameof(services)), user)
    {
    }

    /// <summary>Service-level construction keeps isolated rendering tests off a shop database.</summary>
    public PhysicalAuditViewModel(PhysicalAuditService physicalAudit, User user)
    {
        _physicalAudit = physicalAudit ?? throw new ArgumentNullException(nameof(physicalAudit));
        _user = user ?? throw new ArgumentNullException(nameof(user));

        RefreshCommand = new RelayCommand(Load);
        BackCommand = new RelayCommand(Back);
        ShowAllCabinetsCommand = new RelayCommand(ShowAllCabinets);
        OpenCabinetCommand = new RelayCommand<PhysicalAuditCabinet>(OpenCabinet);
        OpenBinCommand = new RelayCommand<PhysicalAuditBin>(OpenBin);
        OpenBinDetailsCommand = new RelayCommand<PhysicalAuditBin>(OpenBinDetails);
        OpenSelectedBinDetailsCommand = new RelayCommand(() => OpenBinDetails(_selectedBin));
        OpenMedicineCommand = new RelayCommand<PhysicalAuditItem>(OpenMedicine);
        OpenHistoryCommand = new RelayCommand<PhysicalAuditRun>(OpenHistory);
        OpenReportCommand = new RelayCommand<PhysicalAuditReportRow>(OpenReport);
        NewCabinetCommand = new RelayCommand(NewCabinet);
        StartRunCommand = new RelayCommand(StartRun);
        CompleteRunCommand = new RelayCommand(CompleteRun);
        SaveCountsCommand = new RelayCommand(SaveCounts);
        ToggleCheckedCommand = new RelayCommand(ToggleChecked);
        SearchBatchesCommand = new RelayCommand(SearchBatches);
        AssignStockCommand = new RelayCommand(AssignStock);
        ApplyHistoryCommand = new RelayCommand(() => { _historyPage = 1; LoadHistoryCore(); });
        ApplyReportsCommand = new RelayCommand(() => { _reportPage = 1; LoadReportsCore(); });
        PreviousHistoryCommand = new RelayCommand(() => { if (_historyPage > 1) { _historyPage--; LoadHistoryCore(); } });
        NextHistoryCommand = new RelayCommand(() => { if (_historyPage < _historyPageCount) { _historyPage++; LoadHistoryCore(); } });
        PreviousReportsCommand = new RelayCommand(() => { if (_reportPage > 1) { _reportPage--; LoadReportsCore(); } });
        NextReportsCommand = new RelayCommand(() => { if (_reportPage < _reportPageCount) { _reportPage++; LoadReportsCore(); } });
        InitializeLocationNameCommands();

        Load();
    }

    public event Action? BoardChanged;
    public event Action? BinSelectionChanged;
    public event Action<PhysicalAuditBinStockViewModel>? BinDetailsRequested;
    public event Action<PhysicalAuditLocationEditorViewModel>? LocationEditorRequested;
    public event Action<RenameBinViewModel>? RenameBinRequested;
    public event Action<PhysicalAuditCabinetEditorViewModel>? CabinetEditorRequested;

    public PhysicalAuditLocationEditorViewModel? LocationEditor { get; private set; }
    public RenameBinViewModel? RenameBinEditor { get; private set; }
    public PhysicalAuditCabinetEditorViewModel? CabinetEditor { get; private set; }
    public PhysicalAuditBinStockViewModel? BinStockEditor { get; private set; }

    public ObservableCollection<PhysicalAuditCabinet> Cabinets { get; } = new();
    public ObservableCollection<PhysicalAuditCabinet> CabinetChoices { get; } = new();
    public ObservableCollection<PhysicalAuditBin> DetailBins { get; } = new();
    public ObservableCollection<PhysicalAuditBin> ClosedBins { get; } = new();
    public ObservableCollection<PhysicalAuditRun> HistoryRows { get; } = new();
    public ObservableCollection<PhysicalAuditReportRow> ReportRows { get; } = new();
    public ObservableCollection<PhysicalAuditCountRow> CountRows { get; } = new();
    public ObservableCollection<PhysicalAuditItem> BatchChoices { get; } = new();

    public IReadOnlyList<string> Filters { get; } = new[] { "All", "Expired", "Near Expiry", "Shortage", "Excess", "Pending" };
    public IReadOnlyList<int> PageSizes { get; } = new[] { 25, 50, 100, 200, 500 };

    public RelayCommand RefreshCommand { get; }
    public RelayCommand BackCommand { get; }
    public RelayCommand ShowAllCabinetsCommand { get; }
    public RelayCommand<PhysicalAuditCabinet> OpenCabinetCommand { get; }
    public RelayCommand<PhysicalAuditBin> OpenBinCommand { get; }
    public RelayCommand<PhysicalAuditBin> OpenBinDetailsCommand { get; }
    public RelayCommand OpenSelectedBinDetailsCommand { get; }
    public RelayCommand<PhysicalAuditItem> OpenMedicineCommand { get; }
    public RelayCommand<PhysicalAuditRun> OpenHistoryCommand { get; }
    public RelayCommand<PhysicalAuditReportRow> OpenReportCommand { get; }
    public RelayCommand NewCabinetCommand { get; }
    public RelayCommand StartRunCommand { get; }
    public RelayCommand CompleteRunCommand { get; }
    public RelayCommand SaveCountsCommand { get; }
    public RelayCommand ToggleCheckedCommand { get; }
    public RelayCommand SearchBatchesCommand { get; }
    public RelayCommand AssignStockCommand { get; }
    public RelayCommand ApplyHistoryCommand { get; }
    public RelayCommand ApplyReportsCommand { get; }
    public RelayCommand PreviousHistoryCommand { get; }
    public RelayCommand NextHistoryCommand { get; }
    public RelayCommand PreviousReportsCommand { get; }
    public RelayCommand NextReportsCommand { get; }

    public bool CanEditLayout => _user.IsOwner;
    public bool CanChangeLayout => CanEditLayout && _currentRun is null;
    public string LayoutStatusText => !_user.IsOwner
        ? "Only the owner can change cabinet layout or names."
        : _currentRun is not null
            ? PhysicalAuditService.OpenAuditLayoutMessage
            : "Only the owner can edit rows, columns and names. Complete or close an open audit first.";
    public string OpenAuditQuantityMessage => PhysicalAuditService.OpenAuditQuantityMessage;
    public bool CanGoBack => _navigation.Count > 0;
    public bool IsBinVisible => _selectedBin is not null && _medicineDetail is null && _binDetailVisible;
    public bool IsMedicineVisible => _medicineDetail is not null;
    public bool IsRunDetailVisible => _showRunDetail && _selectedRun is not null;
    public bool IsDetailVisible => IsBinVisible || IsMedicineVisible || IsRunDetailVisible;
    public bool CanEditCurrentBin => _selectedBin is { Active: true } && !_showRunDetail;
    public bool CanAssign => CanEditCurrentBin && _currentRun is null;
    public bool IsAuditOpen => _currentRun is not null;
    public bool IsHistoricalDetail => _showRunDetail;

    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (!SetProperty(ref _selectedTab, value) || _restoring) return;
            if (value == 0)
            {
                _showRunDetail = false;
                _selectedRun = null;
                _detailBoard = null;
                DetailBins.Clear();
                _selectedBin = null;
                _medicineDetail = null;
                _binDetailVisible = false;
                RaiseDetailProperties();
            }
            LoadTabData(value);
            OnPropertyChanged(nameof(EmptyHint));
        }
    }

    public string SelectedFilter
    {
        get => _selectedFilter;
        set { if (SetProperty(ref _selectedFilter, value) && !_restoring) ApplyFilters(); }
    }

    public bool ProblemsFirst
    {
        get => _problemsFirst;
        set { if (SetProperty(ref _problemsFirst, value) && !_restoring) ApplyFilters(); }
    }

    public int PageSize
    {
        get => _pageSize;
        set
        {
            if (!SetProperty(ref _pageSize, value) || _loading || _restoring) return;
            _historyPage = 1;
            _reportPage = 1;
            LoadHistoryCore();
            LoadReportsCore();
        }
    }

    public int HistoryPage { get => _historyPage; private set => SetProperty(ref _historyPage, value); }
    public int ReportPage { get => _reportPage; private set => SetProperty(ref _reportPage, value); }
    public int HistoryTotal { get => _historyTotal; private set => SetProperty(ref _historyTotal, value); }
    public int ReportTotal { get => _reportTotal; private set => SetProperty(ref _reportTotal, value); }
    public int HistoryPageCount { get => _historyPageCount; private set => SetProperty(ref _historyPageCount, value); }
    public int ReportPageCount { get => _reportPageCount; private set => SetProperty(ref _reportPageCount, value); }
    public string HistoryPageLabel => "Page " + HistoryPage + " of " + Math.Max(1, HistoryPageCount) + " · " + HistoryTotal + " run(s)";
    public string ReportPageLabel => "Page " + ReportPage + " of " + Math.Max(1, ReportPageCount) + " · " + ReportTotal + " report row(s)";

    public DateTime? HistoryFromDate { get => _historyFromDate; set => SetProperty(ref _historyFromDate, value); }
    public DateTime? HistoryToDate { get => _historyToDate; set => SetProperty(ref _historyToDate, value); }
    public DateTime? ReportFromDate { get => _reportFromDate; set => SetProperty(ref _reportFromDate, value); }
    public DateTime? ReportToDate { get => _reportToDate; set => SetProperty(ref _reportToDate, value); }
    public string HistorySearchText { get => _historySearchText; set => SetProperty(ref _historySearchText, value); }
    public string ReportSearchText { get => _reportSearchText; set => SetProperty(ref _reportSearchText, value); }

    public string RunDateText { get => _runDateText; set => SetProperty(ref _runDateText, value); }
    public string RunNote { get => _runNote; set => SetProperty(ref _runNote, value); }
    public string BookQtyText { get => _bookQtyText; set => SetProperty(ref _bookQtyText, value); }
    public string AssignmentNote { get => _assignmentNote; set => SetProperty(ref _assignmentNote, value); }
    public string BatchSearchText { get => _batchSearchText; set => SetProperty(ref _batchSearchText, value); }
    public string CabinetSearchText
    {
        get => _cabinetSearchText;
        set
        {
            if (!SetProperty(ref _cabinetSearchText, value ?? string.Empty)) return;
            // This box searches the editor selector only. It must not silently change or clear
            // the board's explicit cabinet selection.
            ApplyCabinetChoices();
        }
    }

    public PhysicalAuditItem? SelectedBatch { get => _selectedBatch; set => SetProperty(ref _selectedBatch, value); }
    public PhysicalAuditBin? SelectedBin
    {
        get => _selectedBin;
        private set
        {
            if (SetProperty(ref _selectedBin, value)) RaiseDetailProperties();
        }
    }
    public PhysicalAuditMedicineDetail? MedicineDetail { get => _medicineDetail; private set { if (SetProperty(ref _medicineDetail, value)) RaiseDetailProperties(); } }
    public PhysicalAuditRun? SelectedRun { get => _selectedRun; private set => SetProperty(ref _selectedRun, value); }

    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public bool IsStatusError { get => _isStatusError; private set => SetProperty(ref _isStatusError, value); }
    public string CurrentRunCaption => _currentRun is null
        ? "No open run · current counts are shown; Save will start a run on the date above."
        : _currentRun.Code + " · " + _currentRun.DateLabel + " · " + _currentRun.StatusLabel;

    /// <summary>A verified empty state, never a failed read presented as an empty shop.</summary>
    public EmptyHint? EmptyHint => EmptyPage.When(
        !IsDetailVisible && (
            (_selectedTab == 0 && _boardLoaded && (
                _board.Cabinets.Count == 0
                || (!Cabinets.SelectMany(cabinet => cabinet.Bins).Any()
                    && (_selectedFilter != Filters[0] || _selectedCabinetId is not null))))
            || (_selectedTab == 1 && _historyLoaded && HistoryRows.Count == 0)
            || (_selectedTab == 2 && _reportLoaded && ReportRows.Count == 0)),
        "Audit",
        searched: (_selectedTab == 0 && (_selectedFilter != Filters[0] || _selectedCabinetId is not null))
            || (_selectedTab == 1 && (HistoryFromDate is not null || HistoryToDate is not null
                || !string.IsNullOrWhiteSpace(HistorySearchText)))
            || (_selectedTab == 2 && (ReportFromDate is not null || ReportToDate is not null
                || !string.IsNullOrWhiteSpace(ReportSearchText))));

    public string BoardCaption => _showRunDetail && _selectedRun is not null
        ? "Historical run " + _selectedRun.Code + " · " + _selectedRun.DateLabel
        : "Current physical board · " + _asOfDate;
    public string Breadcrumb
    {
        get
        {
            var origin = _detailOrigin;
            if (MedicineDetail is { } medicine && _selectedBin is { } bin)
                return origin + " > " + bin.CabinetName + " > " + bin.LocationLabel + " > " + medicine.ProductName;
            if (_selectedBin is { } selected)
                return origin + " > " + selected.CabinetName + " > " + selected.LocationLabel;
            if (IsRunDetailVisible && _selectedRun is { } run)
            {
                if (_selectedCabinetId is int detailCabinetId)
                {
                    var detailCabinet = _detailBoard?.Cabinets.FirstOrDefault(item => item.Id == detailCabinetId)
                        ?? _board.Cabinets.FirstOrDefault(item => item.Id == detailCabinetId);
                    if (detailCabinet is not null) return origin + " > " + detailCabinet.DisplayName;
                }
                return origin + " > " + run.Code + " · " + run.DateLabel;
            }
            if (_selectedCabinetId is int id)
            {
                var cabinet = _board.Cabinets.FirstOrDefault(item => item.Id == id);
                if (cabinet is not null) return "Audit > " + cabinet.DisplayName;
            }
            return "Audit";
        }
    }

    public void Load()
    {
        _loading = true;
        try
        {
            LoadCurrentRunCore();
            LoadBoardCore(null, _currentRun?.RunDate ?? Clock.Today());
            LoadHistoryCore();
            LoadReportsCore();
            LoadLayoutCore();
        }
        finally { _loading = false; }
        ApplyFilters();
        RaiseDetailProperties();
    }

    private void LoadTabData(int tab)
    {
        if (_loading || _restoring) return;
        if (tab == 1) LoadHistoryCore();
        else if (tab == 2) LoadReportsCore();
    }

    private void LoadBoardCore(int? runId, string? date)
    {
        var result = _physicalAudit.LoadBoard(_user, runId, date);
        if (!result.Ok || result.Value is null)
        {
            _boardLoaded = false;
            SetStatus(result.Error ?? "The physical audit board could not be read.", true);
            OnPropertyChanged(nameof(EmptyHint));
            return;
        }
        _board = result.Value;
        _boardLoaded = true;
        _activeRunId = runId;
        _asOfDate = _board.AsOfDate;
        LoadClosedBinsCore();
        ApplyFilters();
        OnPropertyChanged(nameof(EmptyHint));
    }

    private void LoadClosedBinsCore()
    {
        ClosedBins.Clear();
        if (!_user.IsOwner || _currentRun is not null) return;
        var result = _physicalAudit.ClosedBinRecovery(_user);
        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "Closed-bin recovery could not be read.", true);
            return;
        }
        foreach (var bin in result.Value) ClosedBins.Add(bin);
    }

    private void LoadCurrentRunCore()
    {
        var result = _physicalAudit.CurrentRun(_user);
        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The current audit run could not be read.", true);
            return;
        }
        _currentRun = result.Value;
        if (_currentRun is not null && string.IsNullOrWhiteSpace(_runDateText)) _runDateText = _currentRun.RunDate;
        OnPropertyChanged(nameof(CurrentRunCaption));
        OnPropertyChanged(nameof(RunDateText));
        OnPropertyChanged(nameof(CanChangeLayout));
        OnPropertyChanged(nameof(LayoutStatusText));
        OnPropertyChanged(nameof(IsAuditOpen));
        OnPropertyChanged(nameof(CanAssign));
    }

    private void LoadHistoryCore()
    {
        var result = _physicalAudit.History(_user, DateText(_historyFromDate), DateText(_historyToDate),
            _historyPage, _pageSize, _historySearchText);
        if (!result.Ok || result.Value is null)
        {
            _historyLoaded = false;
            SetStatus(result.Error ?? "Audit history could not be read.", true);
            OnPropertyChanged(nameof(EmptyHint));
            return;
        }
        _historyLoaded = true;
        var page = result.Value;
        if (page.Page > Math.Max(1, page.PageCount))
        {
            _historyPage = Math.Max(1, page.PageCount);
            LoadHistoryCore();
            return;
        }
        HistoryRows.Clear();
        foreach (var row in page.Items) HistoryRows.Add(row);
        HistoryTotal = page.Total;
        HistoryPage = page.Page;
        HistoryPageCount = page.PageCount;
        OnPropertyChanged(nameof(HistoryPageLabel));
        OnPropertyChanged(nameof(EmptyHint));
    }

    private void LoadReportsCore()
    {
        var result = _physicalAudit.Reports(_user, DateText(_reportFromDate), DateText(_reportToDate),
            _reportPage, _pageSize, _reportSearchText);
        if (!result.Ok || result.Value is null)
        {
            _reportLoaded = false;
            SetStatus(result.Error ?? "Audit reports could not be read.", true);
            OnPropertyChanged(nameof(EmptyHint));
            return;
        }
        _reportLoaded = true;
        var page = result.Value;
        if (page.Page > Math.Max(1, page.PageCount))
        {
            _reportPage = Math.Max(1, page.PageCount);
            LoadReportsCore();
            return;
        }
        ReportRows.Clear();
        foreach (var row in page.Items) ReportRows.Add(row);
        ReportTotal = page.Total;
        ReportPage = page.Page;
        ReportPageCount = page.PageCount;
        OnPropertyChanged(nameof(ReportPageLabel));
        OnPropertyChanged(nameof(EmptyHint));
    }

    public void RefreshAfterLocationEditor() => ReloadAfterWrite();

    public void RefreshAfterCabinetEditor(int? cabinetId = null)
    {
        ReloadAfterWrite();
        if (cabinetId is > 0)
        {
            var cabinet = LocationCabinets.FirstOrDefault(item => item.Id == cabinetId);
            _selectedLocationCabinet = cabinet;
            _selectedCabinetId = cabinet?.Active == true ? cabinet.Id : null;
            OnPropertyChanged(nameof(SelectedLocationCabinet));
            ApplyFilters();
            ApplyCabinetChoices();
        }
    }

    public void RefreshAfterRenameBin(int binId) => ReloadAfterWrite(binId);

    /// <summary>Return from the Part 3 popup to the same cabinet/bin with fresh map projections.</summary>
    public void RefreshAfterBinStock(PhysicalAuditBin bin)
    {
        if (bin is null) return;
        _selectedCabinetId = bin.CabinetId;
        SelectedBin = bin;
        _binDetailVisible = false;
        ReloadAfterWrite(bin.Id);
        BinSelectionChanged?.Invoke();
    }

    private void LoadLayoutCore()
    {
        var result = _physicalAudit.Layout(_user);
        if (!result.Ok || result.Value is null) return;
        LoadLocationCabinets(result.Value);
        ApplyCabinetChoices();
    }

    private void ApplyCabinetChoices()
    {
        CabinetChoices.Clear();
        foreach (var cabinet in LocationCabinets.Where(item => string.IsNullOrWhiteSpace(_cabinetSearchText)
                     || item.DisplayName.Contains(_cabinetSearchText, StringComparison.OrdinalIgnoreCase)))
            CabinetChoices.Add(cabinet);
        if (_selectedLocationCabinet is null
            || CabinetChoices.All(item => item.Id != _selectedLocationCabinet.Id))
        {
            _selectedLocationCabinet = CabinetChoices.FirstOrDefault(item => item.Active)
                ?? CabinetChoices.FirstOrDefault();
            OnPropertyChanged(nameof(SelectedLocationCabinet));
        }
        OnPropertyChanged(nameof(CabinetChoices));
    }

    private static string? DateText(DateTime? value) =>
        value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private void SetStatus(string message, bool isError)
    {
        StatusText = message;
        IsStatusError = isError;
    }

    private void RaiseDetailProperties()
    {
        OnPropertyChanged(nameof(IsBinVisible));
        OnPropertyChanged(nameof(IsMedicineVisible));
        OnPropertyChanged(nameof(IsRunDetailVisible));
        OnPropertyChanged(nameof(IsDetailVisible));
        OnPropertyChanged(nameof(CanEditCurrentBin));
        OnPropertyChanged(nameof(CanAssign));
        OnPropertyChanged(nameof(IsAuditOpen));
        OnPropertyChanged(nameof(IsHistoricalDetail));
        OnPropertyChanged(nameof(Breadcrumb));
        OnPropertyChanged(nameof(BoardCaption));
        OnPropertyChanged(nameof(CurrentRunCaption));
        OnPropertyChanged(nameof(EmptyHint));
        OnPropertyChanged(nameof(CanGoBack));
    }
}
