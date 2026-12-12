using System.Collections.ObjectModel;
using System.IO;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Microsoft.Win32;

namespace Area11.Desktop.ViewModels;

/// <summary>Safe opening, audited drawer-to-Safe movements, counts and Owner-only variance decisions.</summary>
public sealed class SafeCashViewModel : ObservableObject, IEmptyPage
{
    public EmptyHint? EmptyHint => EmptyPage.When(_historyLoaded && Ledger.Count == 0, "Safe & cash control");

    private readonly AppServices _services;
    private readonly User _user;
    private readonly Action? _openShift;
    private bool _hasCashAccess;
    private bool _canManageCash;
    private bool _hasOpenShift;
    private bool _isInitialized;
    private bool _historyLoaded;
    private long _safeBalancePaisa;
    private SafeOpening? _opening;
    private string _shiftStatus = "Check the shift before recording a cash movement.";
    private string _statusText = "Loading Safe and cash history…";
    private bool _isStatusError;
    private string _openingOperationId = Guid.NewGuid().ToString("N");
    private string _movementOperationId = Guid.NewGuid().ToString("N");
    private string _countOperationId = Guid.NewGuid().ToString("N");
    private string _resolutionOperationId = Guid.NewGuid().ToString("N");
    private SafeVerifierCandidate? _selectedVerifier;
    private SafeVariance? _selectedVariance;
    private CashMovementOption? _selectedMovement;
    private CashDrawingBalance? _selectedDrawing;
    private SafeReasonOption? _selectedCountReason;
    private SafeReasonOption? _selectedRecountReason;
    private SafeResolutionOption? _selectedResolution;
    private string _denominationsText = "500:0";
    private string _openingReason = "Phase 1 opening count";
    private string _openingNote = string.Empty;
    private string _photoName = "No photo attached (optional)";
    private byte[]? _photoBytes;
    private string _movementAmountText = string.Empty;
    private string _movementReason = string.Empty;
    private string _movementNote = string.Empty;
    private string _countAmountText = string.Empty;
    private string _countNote = string.Empty;
    private string _resolutionReason = string.Empty;
    private string _resolutionNote = string.Empty;
    private string _recountAmountText = string.Empty;
    private string _recountNote = string.Empty;

    public SafeCashViewModel(AppServices services, User user, Action? openShift = null)
    {
        _services = services;
        _user = user;
        _openShift = openShift;
        _selectedMovement = MovementKinds.FirstOrDefault(option => option.Kind == CashMovementKinds.CashDrop);
        _selectedCountReason = VarianceReasons.FirstOrDefault(option => option.Code == "unknown");
        _selectedRecountReason = VarianceReasons.FirstOrDefault(option => option.Code == "unknown");
        _selectedResolution = ResolutionActions.FirstOrDefault(option => option.Action == "investigate");

        RefreshCommand = new RelayCommand(Load);
        OpenShiftCommand = new RelayCommand(() => _openShift?.Invoke(), () => CanManageCash);
        BrowsePhotoCommand = new RelayCommand(ChoosePhoto);
        InitializeCommand = new RelayCommand(InitializeOpening);
        DesignateVerifierCommand = new RelayCommand(ToggleVerifierDesignation);
        MovementCommand = new RelayCommand(RecordMovement);
        CountCommand = new RelayCommand(RecordCount);
        ResolveCommand = new RelayCommand(ResolveVariance);
        Load();
    }

    public ObservableCollection<SafeCashLedgerEntry> Ledger { get; } = new();
    public ObservableCollection<SafeVariance> Variances { get; } = new();
    public ObservableCollection<SafeVerifierCandidate> Verifiers { get; } = new();
    public ObservableCollection<CashDrawingBalance> CashDrawings { get; } = new();
    public ObservableCollection<CashMovementResult> Movements { get; } = new();

    public IReadOnlyList<CashMovementOption> MovementKinds { get; } = new[]
    {
        new CashMovementOption(CashMovementKinds.CashDrop, "Cash Drop: drawer → Safe", ownerOnly: false),
        new CashMovementOption(CashMovementKinds.SafeWithdrawal, "Safe → drawer", ownerOnly: false),
        new CashMovementOption(CashMovementKinds.CapitalInjection, "Owner Capital Injection → drawer", ownerOnly: true),
        new CashMovementOption(CashMovementKinds.DrawingReversal, "Reverse an original cash drawing", ownerOnly: true)
    };

    public IReadOnlyList<SafeReasonOption> VarianceReasons { get; } = SafeVarianceReasons.Labels
        .Select(pair => new SafeReasonOption(pair.Key, pair.Value)).ToList();

    public IReadOnlyList<SafeResolutionOption> ResolutionActions { get; } = new[]
    {
        new SafeResolutionOption("investigate", "Keep open for investigation"),
        new SafeResolutionOption("recount", "Close this count and record a recount"),
        new SafeResolutionOption("adjust", "Post a linked ledger adjustment")
    };

    public RelayCommand RefreshCommand { get; }
    public RelayCommand OpenShiftCommand { get; }
    public RelayCommand BrowsePhotoCommand { get; }
    public RelayCommand InitializeCommand { get; }
    public RelayCommand DesignateVerifierCommand { get; }
    public RelayCommand MovementCommand { get; }
    public RelayCommand CountCommand { get; }
    public RelayCommand ResolveCommand { get; }

    public bool CanWork => _hasCashAccess;
    public bool CanManageCash => _canManageCash;
    public bool HasOpenShift => _hasOpenShift;
    public bool CanOpenShiftPage => CanManageCash;
    public bool IsOwner => _user.IsOwner;
    public bool IsInitialized => _isInitialized;
    public bool NeedsOpening => !_isInitialized;
    public bool CanInitialize => CanWork && IsOwner && !_isInitialized;
    public bool HasPhoto => _photoBytes is { Length: > 0 };
    public SafeOpening? Opening => _opening;
    public string SafeBalanceText => Money.Format(_safeBalancePaisa);
    public string ShiftStatus
    {
        get => _shiftStatus;
        private set => SetProperty(ref _shiftStatus, value);
    }
    public bool HasOpenVariances => Variances.Any(row => row.IsOpen);
    public string OpeningStateText => _isInitialized
        ? "Opening locked · " + Money.Format(_safeBalancePaisa) + " current ledger balance"
        : "No verified opening yet · Cash Drop and Safe withdrawals stay disabled";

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

    public SafeVerifierCandidate? SelectedVerifier
    {
        get => _selectedVerifier;
        set
        {
            if (SetProperty(ref _selectedVerifier, value))
            {
                OnPropertyChanged(nameof(CanDesignateSelectedVerifier));
                OnPropertyChanged(nameof(VerifierButtonText));
            }
        }
    }

    public bool CanDesignateSelectedVerifier => IsOwner && !_isInitialized
        && SelectedVerifier is { IsManager: false };

    public string VerifierButtonText => SelectedVerifier?.IsDesignated == true
        ? "Remove nomination" : "Nominate as verifier";

    public SafeVariance? SelectedVariance
    {
        get => _selectedVariance;
        set
        {
            if (SetProperty(ref _selectedVariance, value))
            {
                OnPropertyChanged(nameof(CanResolveSelectedVariance));
                OnPropertyChanged(nameof(CanAdjustSelectedVariance));
                OnPropertyChanged(nameof(CanApplyResolution));
            }
        }
    }

    public bool CanResolveSelectedVariance => CanWork && IsOwner && SelectedVariance is { IsOpen: true };
    public bool CanAdjustSelectedVariance => CanResolveSelectedVariance
        && SelectedVariance?.ReasonCode != "unknown"
        && SelectedResolution?.Action == "adjust";
    public bool CanApplyResolution => CanResolveSelectedVariance
        && (SelectedResolution?.Action != "adjust" || SelectedVariance?.ReasonCode != "unknown");

    public CashMovementOption? SelectedMovement
    {
        get => _selectedMovement;
        set
        {
            if (SetProperty(ref _selectedMovement, value))
            {
                OnPropertyChanged(nameof(MovementNeedsDrawing));
                OnPropertyChanged(nameof(CanRecordMovement));
                OnPropertyChanged(nameof(MovementButtonText));
            }
        }
    }

    public bool MovementNeedsDrawing => SelectedMovement?.Kind == CashMovementKinds.DrawingReversal;
    public bool CanRecordMovement => CanManageCash && HasOpenShift && SelectedMovement is not null
        && (!SelectedMovement.OwnerOnly || IsOwner)
        && (SelectedMovement.Kind is not (CashMovementKinds.CashDrop or CashMovementKinds.SafeWithdrawal) || IsInitialized);
    public string MovementButtonText => SelectedMovement?.Kind == CashMovementKinds.CashDrop
        ? "Record Cash Drop" : SelectedMovement?.Kind == CashMovementKinds.SafeWithdrawal
            ? "Move Safe cash to drawer" : SelectedMovement?.Kind == CashMovementKinds.DrawingReversal
                ? "Record linked reversal" : "Record Capital Injection";

    public CashDrawingBalance? SelectedDrawing
    {
        get => _selectedDrawing;
        set => SetProperty(ref _selectedDrawing, value);
    }

    public SafeReasonOption? SelectedCountReason
    {
        get => _selectedCountReason;
        set => SetProperty(ref _selectedCountReason, value);
    }

    public SafeReasonOption? SelectedRecountReason
    {
        get => _selectedRecountReason;
        set => SetProperty(ref _selectedRecountReason, value);
    }

    public SafeResolutionOption? SelectedResolution
    {
        get => _selectedResolution;
        set
        {
            if (SetProperty(ref _selectedResolution, value))
            {
                OnPropertyChanged(nameof(CanResolveSelectedVariance));
                OnPropertyChanged(nameof(CanAdjustSelectedVariance));
                OnPropertyChanged(nameof(CanApplyResolution));
            }
        }
    }

    public string DenominationsText { get => _denominationsText; set => SetProperty(ref _denominationsText, value); }
    public string OpeningReason { get => _openingReason; set => SetProperty(ref _openingReason, value); }
    public string OpeningNote { get => _openingNote; set => SetProperty(ref _openingNote, value); }
    public string PhotoName { get => _photoName; private set => SetProperty(ref _photoName, value); }
    public string MovementAmountText { get => _movementAmountText; set => SetProperty(ref _movementAmountText, value); }
    public string MovementReason { get => _movementReason; set => SetProperty(ref _movementReason, value); }
    public string MovementNote { get => _movementNote; set => SetProperty(ref _movementNote, value); }
    public string CountAmountText { get => _countAmountText; set => SetProperty(ref _countAmountText, value); }
    public string CountNote { get => _countNote; set => SetProperty(ref _countNote, value); }
    public string ResolutionReason { get => _resolutionReason; set => SetProperty(ref _resolutionReason, value); }
    public string ResolutionNote { get => _resolutionNote; set => SetProperty(ref _resolutionNote, value); }
    public string RecountAmountText { get => _recountAmountText; set => SetProperty(ref _recountAmountText, value); }
    public string RecountNote { get => _recountNote; set => SetProperty(ref _recountNote, value); }

    private void Load()
    {
        try
        {
            var result = _services.SafeCash.Overview(_user);
            if (!result.Ok || result.Value is null)
            {
                _historyLoaded = false;
                _hasCashAccess = false;
                _canManageCash = false;
                _hasOpenShift = false;
                _isInitialized = false;
                _safeBalancePaisa = 0;
                _opening = null;
                ShiftStatus = "Shift state is not confirmed. Refresh before recording a cash movement.";
                Ledger.Clear(); Variances.Clear(); Verifiers.Clear(); CashDrawings.Clear(); Movements.Clear();
                OnPropertyChanged(nameof(Opening));
                RaiseAccessState();
                SetStatus(result.Error ?? "Safe history could not be confirmed. Refresh before recording money.", true);
                return;
            }

            _hasCashAccess = true;
            _canManageCash = _services.Permissions.Can(_user, Modules.Cash);
            var shiftState = _canManageCash ? _services.Shifts.DrawerState(_user) : null;
            _hasOpenShift = shiftState is { Ok: true, Value: true };
            ShiftStatus = !_canManageCash
                ? "Counting is available for Cashiers and Supervisors. A Cash/shift permission is needed to move drawer cash."
                : shiftState is not { Ok: true }
                    ? "Shift state is not confirmed. Refresh the Shift page before recording cash."
                    : _hasOpenShift
                        ? "Open shift confirmed. Every cash movement will be linked to this shift."
                        : "No cash shift is open. Open the shift before recording a physical cash movement.";
            _historyLoaded = true;
            _isInitialized = result.Value.IsInitialized;
            _safeBalancePaisa = result.Value.BalancePaisa;
            _opening = result.Value.Opening;
            OnPropertyChanged(nameof(Opening));
            Ledger.Clear();
            foreach (var row in result.Value.Ledger) Ledger.Add(row);
            Variances.Clear();
            foreach (var row in result.Value.Variances) Variances.Add(row);

            var roster = _canManageCash ? _services.SafeCash.Verifiers(_user) : null;
            Verifiers.Clear();
            if (roster is { Ok: true, Value: not null })
                foreach (var row in roster.Value) Verifiers.Add(row);

            var drawings = _canManageCash ? _services.SafeCash.UnreversedCashDrawings(_user) : null;
            CashDrawings.Clear();
            if (drawings is { Ok: true, Value: not null })
                foreach (var row in drawings.Value) CashDrawings.Add(row);

            var movements = _canManageCash ? _services.SafeCash.Movements(_user) : null;
            Movements.Clear();
            if (movements is { Ok: true, Value: not null })
                foreach (var row in movements.Value) Movements.Add(row);

            SelectedVerifier = SelectedVerifier is null ? Verifiers.FirstOrDefault(row => row.CanVerify) : Verifiers.FirstOrDefault(row => row.UserId == SelectedVerifier.UserId);
            SelectedVariance = SelectedVariance is null ? Variances.FirstOrDefault(row => row.IsOpen) : Variances.FirstOrDefault(row => row.Id == SelectedVariance.Id);
            SelectedDrawing = SelectedDrawing is null ? CashDrawings.FirstOrDefault() : CashDrawings.FirstOrDefault(row => row.Id == SelectedDrawing.Id);
            RaiseAccessState();
            SetStatus(_isInitialized
                ? "Safe history loaded. The balance comes only from the immutable ledger; counts never change it."
                : "Safe is not initialized. Owner must count and record a denomination breakdown, then a separate Supervisor/nominated verifier confirms it. Cash Drop remains disabled.", false);
        }
        catch (Exception exception)
        {
            _services.Log.Error("Safe page refresh failed.", exception);
            _historyLoaded = false;
            _hasCashAccess = false;
            RaiseAccessState();
            SetStatus("Safe data could not be confirmed. Refresh before taking or moving cash.", true);
        }
    }

    private void InitializeOpening()
    {
        if (!CanInitialize) { SetStatus("Only the Owner can initialize the Safe once, before any ledger movement.", true); return; }
        if (SelectedVerifier is null || !SelectedVerifier.CanVerify)
        {
            SetStatus("Choose a Manager/Supervisor or an Owner-nominated verifier. The Owner cannot verify their own count.", true);
            return;
        }
        if (!TryParseDenominations(DenominationsText, out var denominations, out var parseError))
        {
            SetStatus(parseError, true);
            return;
        }
        var result = _services.SafeCash.InitializeOpening(_user, new SafeOpeningInput
        {
            VerifiedByUserId = SelectedVerifier.UserId,
            DenominationCounts = denominations,
            Reason = OpeningReason,
            Note = OpeningNote,
            PhotoBytes = _photoBytes
        }, _openingOperationId);
        if (!result.Ok || result.Value is null)
        {
            if (result.NoCommitConfirmed) _openingOperationId = Guid.NewGuid().ToString("N");
            SetStatus(result.Error ?? "The verified Safe opening was not saved.", true);
            LoadAfterFailure();
            return;
        }
        _openingOperationId = Guid.NewGuid().ToString("N");
        _photoBytes = null;
        PhotoName = "No photo attached (optional)";
        Load();
        SetStatus("OPENING LOCKED. " + result.Value.OpeningLabel + " counted by " + result.Value.CountedByName
            + ", verified by " + result.Value.VerifiedByName + ". The opening cannot be edited; later corrections need a linked ledger entry.", false);
    }

    private void ChoosePhoto()
    {
        if (!CanInitialize) return;
        var dialog = new OpenFileDialog
        {
            Title = "Choose an optional Safe-opening photo",
            Filter = "Images|*.jpg;*.jpeg;*.png;*.gif;*.bmp|All files|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var bytes = File.ReadAllBytes(dialog.FileName);
            if (bytes.Length > SafeCashService.MaximumPhotoBytes)
            {
                SetStatus("The optional Safe photo must be 12 MB or smaller.", true);
                return;
            }
            _photoBytes = bytes;
            PhotoName = Path.GetFileName(dialog.FileName) + " · " + bytes.Length.ToString("N0") + " bytes";
            OnPropertyChanged(nameof(HasPhoto));
            SetStatus("Photo selected. It will be stored with the verified opening and included in the database backup.", false);
        }
        catch (Exception exception)
        {
            _services.Log.Error("Safe-opening photo could not be read.", exception);
            SetStatus("The optional photo could not be read. The opening can still be saved without it.", true);
        }
    }

    private void ToggleVerifierDesignation()
    {
        if (!CanDesignateSelectedVerifier || SelectedVerifier is null) return;
        var result = _services.SafeCash.NominateOpeningVerifier(_user, SelectedVerifier.UserId, !SelectedVerifier.IsDesignated);
        if (!result.Ok) { SetStatus(result.Error ?? "Verifier nomination could not be saved.", true); return; }
        Load();
        SelectedVerifier = Verifiers.FirstOrDefault(row => row.UserId == SelectedVerifier?.UserId);
        SetStatus("Verifier nomination updated and audited.", false);
    }

    private void RecordMovement()
    {
        if (!CanRecordMovement || SelectedMovement is null) { SetStatus("This movement is not available for the current account or Safe state.", true); return; }
        if (!TryAmount(MovementAmountText, out var amount, out var error)) { SetStatus(error, true); return; }
        var result = _services.SafeCash.RecordMovement(_user, new CashMovementInput
        {
            Kind = SelectedMovement.Kind,
            AmountPaisa = amount,
            DrawingId = MovementNeedsDrawing ? SelectedDrawing?.Id : null,
            Reason = MovementReason,
            Note = MovementNote
        }, _movementOperationId);
        if (!result.Ok || result.Value is null)
        {
            if (result.NoCommitConfirmed) _movementOperationId = Guid.NewGuid().ToString("N");
            SetStatus(result.Error ?? "Cash movement was not saved.", true);
            LoadAfterFailure();
            return;
        }
        _movementOperationId = Guid.NewGuid().ToString("N");
        MovementAmountText = MovementReason = MovementNote = string.Empty;
        Load();
        SetStatus("SAVED. " + result.Value.KindLabel + " " + result.Value.AmountLabel
            + " in shift " + result.Value.ShiftId + ". Drawer effect " + result.Value.DrawerEffectLabel
            + "; Safe balance " + result.Value.SafeBalanceLabel + ".", false);
    }

    private void RecordCount()
    {
        if (!CanWork || !IsInitialized) { SetStatus("The Safe count is available after the Owner's verified opening.", true); return; }
        if (!TryAmount(CountAmountText, out var amount, out var error)) { SetStatus(error, true); return; }
        var result = _services.SafeCash.RecordCount(_user, new SafeVarianceInput
        {
            CountedPaisa = amount,
            ReasonCode = SelectedCountReason?.Code ?? string.Empty,
            Note = CountNote
        }, _countOperationId);
        if (!result.Ok || result.Value is null)
        {
            if (result.NoCommitConfirmed) _countOperationId = Guid.NewGuid().ToString("N");
            SetStatus(result.Error ?? "Safe count was not saved.", true);
            LoadAfterFailure();
            return;
        }
        _countOperationId = Guid.NewGuid().ToString("N");
        CountAmountText = CountNote = string.Empty;
        Load();
        SetStatus(result.Value.DifferencePaisa == 0
            ? "EXACT. Count and expected Safe balance match; no money moved."
            : "SAFE VARIANCE OPEN. Expected " + result.Value.ExpectedLabel + ", counted " + result.Value.CountedLabel
                + ", difference " + result.Value.DifferenceLabel + ". Safe balance is unchanged; only the Owner can decide the next step.", false);
    }

    private void ResolveVariance()
    {
        if (!CanResolveSelectedVariance || SelectedVariance is null || SelectedResolution is null)
        {
            SetStatus("Only the Owner can resolve a selected open Safe variance.", true);
            return;
        }
        SafeVarianceInput? recount = null;
        if (SelectedResolution.Action == "recount")
        {
            if (!TryAmount(RecountAmountText, out var recountAmount, out var error)) { SetStatus(error, true); return; }
            recount = new SafeVarianceInput
            {
                CountedPaisa = recountAmount,
                ReasonCode = SelectedRecountReason?.Code ?? string.Empty,
                Note = RecountNote
            };
        }
        var result = _services.SafeCash.ResolveCount(_user, new SafeVarianceResolutionInput
        {
            VarianceId = SelectedVariance.Id,
            Action = SelectedResolution.Action,
            Reason = ResolutionReason,
            Note = ResolutionNote,
            Recount = recount
        }, _resolutionOperationId);
        if (!result.Ok || result.Value is null)
        {
            if (result.NoCommitConfirmed) _resolutionOperationId = Guid.NewGuid().ToString("N");
            SetStatus(result.Error ?? "Safe variance decision was not saved.", true);
            LoadAfterFailure();
            return;
        }
        _resolutionOperationId = Guid.NewGuid().ToString("N");
        ResolutionReason = ResolutionNote = RecountAmountText = RecountNote = string.Empty;
        Load();
        SetStatus("OWNER DECISION SAVED. " + result.Value.StatusLabel + ": " + result.Value.ReasonLabel
            + ". The original Safe count and ledger history remain unchanged.", false);
    }

    private static bool TryParseDenominations(string text, out Dictionary<int, int> values, out string error)
    {
        values = new Dictionary<int, int>();
        error = string.Empty;
        foreach (var part in (text ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pieces = part.Split(':', StringSplitOptions.TrimEntries);
            if (pieces.Length != 2
                || !int.TryParse(pieces[0], out var denomination)
                || !int.TryParse(pieces[1], out var count)
                || denomination <= 0 || count < 0)
            {
                error = "Use denomination:count pairs, e.g. 500:4, 100:2. Counts cannot be negative.";
                return false;
            }
            if (!values.TryAdd(denomination, count))
            {
                error = "Enter each denomination once. Combine duplicate denomination counts.";
                return false;
            }
        }
        if (values.Count == 0)
        {
            error = "Enter at least one denomination/count pair, e.g. 500:4, 100:2.";
            return false;
        }
        return true;
    }

    private static bool TryAmount(string text, out long paisa, out string error)
    {
        paisa = 0;
        if (!Money.TryParse(text, out var rupees) || rupees < 0)
        {
            error = "Enter a non-negative amount in rupees.";
            return false;
        }
        try { paisa = Money.ToPaisa(rupees); }
        catch (OverflowException) { error = "That amount is larger than the supported limit."; return false; }
        error = string.Empty;
        return true;
    }

    private void LoadAfterFailure()
    {
        var error = StatusText;
        var isError = IsStatusError;
        Load();
        StatusText = error;
        IsStatusError = isError;
    }

    private void RaiseAccessState()
    {
        OnPropertyChanged(nameof(EmptyHint));
        OnPropertyChanged(nameof(CanWork));
        OnPropertyChanged(nameof(CanManageCash));
        OnPropertyChanged(nameof(HasOpenShift));
        OnPropertyChanged(nameof(CanOpenShiftPage));
        OnPropertyChanged(nameof(IsOwner));
        OnPropertyChanged(nameof(Opening));
        OnPropertyChanged(nameof(ShiftStatus));
        OnPropertyChanged(nameof(IsInitialized));
        OnPropertyChanged(nameof(NeedsOpening));
        OnPropertyChanged(nameof(CanInitialize));
        OnPropertyChanged(nameof(SafeBalanceText));
        OnPropertyChanged(nameof(OpeningStateText));
        OnPropertyChanged(nameof(HasOpenVariances));
        OnPropertyChanged(nameof(CanDesignateSelectedVerifier));
        OnPropertyChanged(nameof(CanResolveSelectedVariance));
        OnPropertyChanged(nameof(CanAdjustSelectedVariance));
        OnPropertyChanged(nameof(CanApplyResolution));
        OnPropertyChanged(nameof(CanRecordMovement));
        OnPropertyChanged(nameof(MovementNeedsDrawing));
        OnPropertyChanged(nameof(MovementButtonText));
        OpenShiftCommand.RaiseCanExecuteChanged();
    }

    private void SetStatus(string text, bool error)
    {
        StatusText = text;
        IsStatusError = error;
    }
}

public sealed class CashMovementOption
{
    public CashMovementOption(string kind, string label, bool ownerOnly)
    {
        Kind = kind; Label = label; OwnerOnly = ownerOnly;
    }
    public string Kind { get; }
    public string Label { get; }
    public bool OwnerOnly { get; }
    public override string ToString() => Label;
}

public sealed class SafeReasonOption
{
    public SafeReasonOption(string code, string label) { Code = code; Label = label; }
    public string Code { get; }
    public string Label { get; }
    public override string ToString() => Label;
}

public sealed class SafeResolutionOption
{
    public SafeResolutionOption(string action, string label) { Action = action; Label = label; }
    public string Action { get; }
    public string Label { get; }
    public override string ToString() => Label;
}
