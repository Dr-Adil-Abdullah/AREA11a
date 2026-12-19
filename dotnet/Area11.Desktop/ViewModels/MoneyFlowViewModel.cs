using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>Read-only cash and wallet flow, backed by one authorized Core snapshot.</summary>
public sealed class MoneyFlowViewModel : ObservableObject, IEmptyPage
{
    private readonly AppServices _services;
    private readonly User _user;
    private ReportRange _range = ReportRange.Today;
    private bool _loaded;
    private bool _readSucceeded;
    private MoneyFlowTotals _totals = new();
    private MoneyFlowBuckets _buckets = new();
    private string _periodLabel = string.Empty;
    private string _statusText = string.Empty;
    private bool _isStatusError;
    private string _selectedBucket = "total";
    private string _quickFilter = MoneyFlowFilters.All;
    private MoneyFlowMovement? _selectedMovement;

    public MoneyFlowViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        TodayCommand = new RelayCommand(() => Select(ReportRange.Today));
        WeekCommand = new RelayCommand(() => Select(ReportRange.Last7));
        Last30Command = new RelayCommand(() => Select(ReportRange.Last30));
        ThisMonthCommand = new RelayCommand(() => Select(ReportRange.ThisMonth));
        RefreshCommand = new RelayCommand(Load);
        ExportCommand = new RelayCommand(Export);

        DrawerBucketCommand = new RelayCommand(() => SelectBucket("drawer"));
        SafeBucketCommand = new RelayCommand(() => SelectBucket("safe"));
        WalletsBucketCommand = new RelayCommand(() => SelectBucket("wallets"));
        TotalBucketCommand = new RelayCommand(() => SelectBucket("total"));

        AllFilterCommand = new RelayCommand(() => SelectFilter(MoneyFlowFilters.All));
        ReturnsFilterCommand = new RelayCommand(() => SelectFilter(MoneyFlowFilters.Returns));
        ExpensesFilterCommand = new RelayCommand(() => SelectFilter(MoneyFlowFilters.Expenses));
        KhataAdvanceFilterCommand = new RelayCommand(() => SelectFilter(MoneyFlowFilters.KhataAdvance));
        SafeTransfersFilterCommand = new RelayCommand(() => SelectFilter(MoneyFlowFilters.SafeTransfers));
        ShiftAdjustmentsFilterCommand = new RelayCommand(() => SelectFilter(MoneyFlowFilters.ShiftAdjustments));
        DoctorBonusFilterCommand = new RelayCommand(() => SelectFilter(MoneyFlowFilters.DoctorBonus));
        Load();
    }

    public ObservableCollection<MoneyFlowMovement> Movements { get; } = new();

    public ObservableCollection<MoneyFlowMovement> FilteredMovements { get; } = new();

    public ObservableCollection<MoneyFlowMovement> PendingOnline { get; } = new();

    public ObservableCollection<MoneyFlowMovement> FilteredPendingOnline { get; } = new();

    public ObservableCollection<MoneyFlowRecord> ReconciliationRecords { get; } = new();

    public ObservableCollection<MoneyFlowRecord> FilteredReconciliationRecords { get; } = new();

    public MoneyFlowTotals Totals
    {
        get => _totals;
        private set => SetProperty(ref _totals, value);
    }

    public MoneyFlowBuckets Buckets
    {
        get => _buckets;
        private set
        {
            if (SetProperty(ref _buckets, value))
                OnPropertyChanged(nameof(WalletBalancesText));
        }
    }

    public string WalletBalancesText => Buckets.Wallets.Count == 0
        ? "No online wallets have been recorded."
        : string.Join("   ·   ", Buckets.Wallets.Select(wallet => wallet.Tag + " " + wallet.BalanceLabel));

    public string PeriodLabel
    {
        get => _periodLabel;
        private set => SetProperty(ref _periodLabel, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool IsStatusError
    {
        get => _isStatusError;
        private set => SetProperty(ref _isStatusError, value);
    }

    public string SelectedBucket
    {
        get => _selectedBucket;
        private set
        {
            if (SetProperty(ref _selectedBucket, value))
            {
                OnPropertyChanged(nameof(BucketSelectionText));
                ApplyFilters();
            }
        }
    }

    public string QuickFilter
    {
        get => _quickFilter;
        private set
        {
            if (SetProperty(ref _quickFilter, value))
            {
                OnPropertyChanged(nameof(QuickFilterText));
                ApplyFilters();
            }
        }
    }

    public string BucketSelectionText => SelectedBucket switch
    {
        "drawer" => "Drawer Cash",
        "safe" => "Safe Balance",
        "wallets" => "Online Wallets",
        _ => "Total"
    };

    public string QuickFilterText => QuickFilter switch
    {
        MoneyFlowFilters.Returns => "Returns Only",
        MoneyFlowFilters.Expenses => "Expenses",
        MoneyFlowFilters.KhataAdvance => "Khata / Advance",
        MoneyFlowFilters.SafeTransfers => "Safe Transfers",
        MoneyFlowFilters.ShiftAdjustments => "Shift Adjustments",
        MoneyFlowFilters.DoctorBonus => "Doctor Bonus",
        _ => "All"
    };

    public MoneyFlowMovement? SelectedMovement
    {
        get => _selectedMovement;
        set
        {
            if (SetProperty(ref _selectedMovement, value))
            {
                OnPropertyChanged(nameof(HasSelectedMovement));
                OnPropertyChanged(nameof(SelectedWalkText));
                OnPropertyChanged(nameof(SelectedSourceText));
                OnPropertyChanged(nameof(SelectedMovementTitle));
            }
        }
    }

    public bool HasSelectedMovement => SelectedMovement is not null;

    public string SelectedWalkText => SelectedMovement?.WalkLabel ?? string.Empty;

    public string SelectedSourceText => SelectedMovement is null
        ? string.Empty
        : SelectedMovement.SourceDetailsLabel
          + (SelectedMovement.TransferId.Length == 0 ? string.Empty : " · transfer " + SelectedMovement.TransferId)
          + (SelectedMovement.ShiftId is int shiftId ? " · Shift #" + shiftId : string.Empty);

    public string SelectedMovementTitle => SelectedMovement is null
        ? string.Empty
        : SelectedMovement.Description + " · " + SelectedMovement.DateLabel;

    public EmptyHint? EmptyHint => EmptyPage.When(
        _loaded && _readSucceeded
        && FilteredMovements.Count == 0 && FilteredPendingOnline.Count == 0
        && FilteredReconciliationRecords.Count == 0,
        "Money Flow");

    public RelayCommand TodayCommand { get; }

    public RelayCommand WeekCommand { get; }

    public RelayCommand Last30Command { get; }

    public RelayCommand ThisMonthCommand { get; }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand ExportCommand { get; }

    public bool CanExport => _user.IsOwner;

    public RelayCommand DrawerBucketCommand { get; }

    public RelayCommand SafeBucketCommand { get; }

    public RelayCommand WalletsBucketCommand { get; }

    public RelayCommand TotalBucketCommand { get; }

    public RelayCommand AllFilterCommand { get; }

    public RelayCommand ReturnsFilterCommand { get; }

    public RelayCommand ExpensesFilterCommand { get; }

    public RelayCommand KhataAdvanceFilterCommand { get; }

    public RelayCommand SafeTransfersFilterCommand { get; }

    public RelayCommand ShiftAdjustmentsFilterCommand { get; }

    public RelayCommand DoctorBonusFilterCommand { get; }

    private void Select(ReportRange range)
    {
        _range = range;
        Load();
    }

    private void SelectBucket(string key) => SelectedBucket = key;

    private void SelectFilter(string key) => QuickFilter = key;

    private void ApplyFilters()
    {
        FilteredMovements.Clear();
        foreach (var row in Movements.Where(MatchesBucket).Where(MatchesFilter))
            FilteredMovements.Add(row);

        FilteredPendingOnline.Clear();
        foreach (var row in PendingOnline.Where(MatchesBucket).Where(MatchesFilter))
            FilteredPendingOnline.Add(row);

        FilteredReconciliationRecords.Clear();
        foreach (var row in ReconciliationRecords.Where(MatchesRecordBucket)
                     .Where(record => QuickFilter == MoneyFlowFilters.All || record.FilterKey == QuickFilter))
            FilteredReconciliationRecords.Add(row);

        if (SelectedMovement is not null && !FilteredMovements.Contains(SelectedMovement))
            SelectedMovement = null;

        OnPropertyChanged(nameof(EmptyHint));
    }

    private bool MatchesBucket(MoneyFlowMovement row) => SelectedBucket switch
    {
        "drawer" => row.BucketKey == "drawer",
        "safe" => row.BucketKey == "safe",
        "wallets" => row.BucketKey.StartsWith("wallet:", StringComparison.Ordinal),
        _ => true
    };

    private bool MatchesFilter(MoneyFlowMovement row) =>
        QuickFilter == MoneyFlowFilters.All || row.FilterKey == QuickFilter;

    private bool MatchesRecordBucket(MoneyFlowRecord row) => SelectedBucket switch
    {
        "drawer" => row.ChannelLabel.Contains("drawer", StringComparison.OrdinalIgnoreCase)
                    || row.EventLabel.StartsWith("Shift ", StringComparison.OrdinalIgnoreCase),
        "safe" => row.ChannelLabel.Contains("Safe", StringComparison.OrdinalIgnoreCase),
        "wallets" => row.ChannelLabel.Contains("Wallet", StringComparison.OrdinalIgnoreCase),
        _ => true
    };

    private void Export()
    {
        if (!CanExport) return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Money Flow",
            FileName = "Area11-money-flow-" + Clock.Today() + ".csv",
            DefaultExt = ".csv",
            Filter = "CSV file (*.csv)|*.csv|All files (*.*)|*.*",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog() != true) return;

        var prepared = _services.MoneyFlow.BuildCsv(_range, _user);
        if (!prepared.Ok || prepared.Value is null)
        {
            StatusText = prepared.Error ?? "Money Flow CSV could not be prepared.";
            IsStatusError = true;
            return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, prepared.Value,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            StatusText = "Money Flow CSV saved. The owner-only export event was recorded.";
            IsStatusError = false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            StatusText = "The CSV was prepared and logged, but the selected file could not be written. "
                + "Choose another path and export again. (" + exception.Message + ")";
            IsStatusError = true;
        }
    }

    private void Load()
    {
        _loaded = false;
        _readSucceeded = false;
        OnPropertyChanged(nameof(EmptyHint));

        var result = _services.MoneyFlow.Build(_range, _user);
        if (!result.Ok || result.Value is null)
        {
            ClearRows();
            Totals = new MoneyFlowTotals();
            Buckets = new MoneyFlowBuckets();
            PeriodLabel = string.Empty;
            StatusText = result.Error ?? "Money Flow could not be read.";
            IsStatusError = true;
            _loaded = true;
            OnPropertyChanged(nameof(EmptyHint));
            return;
        }

        var report = result.Value;
        Movements.Clear();
        foreach (var row in report.Movements) Movements.Add(row);
        PendingOnline.Clear();
        foreach (var row in report.PendingOnline) PendingOnline.Add(row);
        ReconciliationRecords.Clear();
        foreach (var row in report.ReconciliationRecords) ReconciliationRecords.Add(row);

        Totals = report.Totals;
        Buckets = report.Buckets;
        PeriodLabel = report.PeriodLabel;
        StatusText = report.HasAnyRows
            ? "Confirmed cash and wallet movement for " + report.Period.Title.ToLowerInvariant() + "."
            : "No cash or wallet movement or reconciliation records in this period.";
        IsStatusError = false;
        _readSucceeded = true;
        _loaded = true;
        ApplyFilters();
    }

    private void ClearRows()
    {
        Movements.Clear();
        FilteredMovements.Clear();
        PendingOnline.Clear();
        FilteredPendingOnline.Clear();
        ReconciliationRecords.Clear();
        FilteredReconciliationRecords.Clear();
        SelectedMovement = null;
    }
}
