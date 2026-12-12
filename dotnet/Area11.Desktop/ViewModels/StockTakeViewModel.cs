using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// Stock-take (F-26, Spec 19.2). The shop has closed and the owner walks the shelves.
///
/// Left: the sheet of the current session - one row per live batch, with **book / counted /
/// difference / value** side by side and an "only differences" switch for the second pass.
/// Right: the box where one number is typed, the "found on the shelf" search for medicine the book
/// does not know, and the two decisions - Apply (owner only, once) or Cancel (with a reason).
///
/// Nothing is corrected while counting: <see cref="StockTakeService.Count"/> only writes the sheet.
/// Stock moves at Apply, and only there.
/// </summary>
public sealed class StockTakeViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// A complete verified empty review may explain an empty page. A failed/partial read is
    /// unknown, never proof of no sessions; existing rows and typed work remain intact.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(_emptyReviewVerified && History.Count == 0, "Stock-take");

    private readonly AppServices _services;
    private readonly User _user;
    private readonly PostingAttemptGuard _posting = new();
    private bool _postingInProgress;
    private StockTakeCountEditForm? _countIntent;
    private StockTakeSessionEditForm? _sessionEdit;
    private StockTakeApplyReceipt? _appliedReceipt;
    private bool _reviewReady;
    private bool _emptyReviewVerified;
    private bool _foundSearchReady;
    private int? _reviewSessionId;
    private int? _openNoteSessionId;

    public string AppliedReceiptCaption => _appliedReceipt is { } receipt
        ? "SAVED receipt: " + receipt.Session.Code + " · " + receipt.Session.StatusLabel
          + " · Short " + receipt.Session.ShortLabel + " · Extra " + receipt.Session.ExtraLabel
        : string.Empty;

    private string _room = string.Empty;
    private string _openNote = string.Empty;
    private string _qtyText = string.Empty;
    private string _unit = "unit";
    private string _lineNote = string.Empty;
    private string _cancelReason = string.Empty;
    private int? _cancelIntentSessionId;
    private string _foundText = string.Empty;
    private string _statusText = "Open a stock-take to freeze the book, then count the shelves.";
    private bool _isStatusError;
    private bool _differencesOnly;
    private StockTakeSession? _session;
    private StockTakeLine? _selectedLine;
    private Product? _foundProduct;

    public StockTakeViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        OpenCommand = new RelayCommand(OpenSession);
        CountCommand = new RelayCommand(Count);
        ClearCommand = new RelayCommand(ClearCount);
        ReviewCountCommand = new RelayCommand(ReviewCount);
        DiscardCountCommand = new RelayCommand(DiscardCount);
        ApplyCommand = new RelayCommand(Apply);
        CancelCommand = new RelayCommand(Cancel);
        RefreshCommand = new RelayCommand(Load);
        FoundSearchCommand = new RelayCommand(SearchFound);
        AddFoundCommand = new RelayCommand(AddFound);
        PrintWindowsCommand = new RelayCommand(PrintWindows);
        PrintSheetCommand = new RelayCommand(PrintSheet);

        Load();
    }

    public ObservableCollection<StockTakeLine> Lines { get; } = new();

    public ObservableCollection<StockTakeSession> History { get; } = new();

    public ObservableCollection<Product> Found { get; } = new();

    public IReadOnlyList<string> Units { get; } = new[] { "unit", "strip", "box" };

    public RelayCommand PrintWindowsCommand { get; }

    public RelayCommand OpenCommand { get; }

    public RelayCommand CountCommand { get; }

    public RelayCommand ClearCommand { get; }

    public RelayCommand ReviewCountCommand { get; }
    public RelayCommand DiscardCountCommand { get; }

    public RelayCommand ApplyCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand FoundSearchCommand { get; }

    public RelayCommand AddFoundCommand { get; }

    /// <summary>Portion 11: the sheet on paper, to walk the shop with and tick off.</summary>
    public RelayCommand PrintSheetCommand { get; }

    public bool IsOwner => _user.IsOwner;

    public bool IsNotOwner => !_user.IsOwner;

    public bool CanManage => _user.CanManage;

    public string Room
    {
        get => _room;
        set
        {
            if (_postingInProgress || !_posting.Ready) return;
            SetProperty(ref _room, value);
        }
    }

    public string OpenNote
    {
        get => _openNote;
        set
        {
            if (_postingInProgress || !_posting.Ready) return;
            if (_openNote != value)
                _openNoteSessionId = string.IsNullOrWhiteSpace(value) ? null : _openNoteSessionId ?? _session?.Id ?? _reviewSessionId;
            SetProperty(ref _openNote, value);
        }
    }

    public string QtyText
    {
        get => _qtyText;
        set
        {
            if (_postingInProgress || !_posting.Ready) return;
            if (_qtyText != value && !string.IsNullOrEmpty(value)) _countIntent ??= _selectedLine?.CountEdit;
            SetProperty(ref _qtyText, value);
        }
    }

    public string Unit
    {
        get => _unit;
        set
        {
            if (_postingInProgress || !_posting.Ready) return;
            if (_unit != value && !string.IsNullOrEmpty(value)) _countIntent ??= _selectedLine?.CountEdit;
            SetProperty(ref _unit, value);
        }
    }

    public string LineNote
    {
        get => _lineNote;
        set
        {
            if (_postingInProgress || !_posting.Ready) return;
            if (_lineNote != value && !string.IsNullOrEmpty(value)) _countIntent ??= _selectedLine?.CountEdit;
            SetProperty(ref _lineNote, value);
        }
    }

    public string CancelReason
    {
        get => _cancelReason;
        set
        {
            if (_postingInProgress || !_posting.Ready) return;
            if (_cancelReason != value)
                _cancelIntentSessionId = string.IsNullOrWhiteSpace(value) ? null : _cancelIntentSessionId ?? _session?.Id;
            SetProperty(ref _cancelReason, value);
        }
    }

    public string FoundText
    {
        get => _foundText;
        set
        {
            if (_postingInProgress || !_posting.Ready) return;
            SetProperty(ref _foundText, value);
        }
    }

    public Product? FoundProduct
    {
        get => _foundProduct;
        set
        {
            if (_postingInProgress || !_posting.Ready) return;
            SetProperty(ref _foundProduct, value);
        }
    }

    public bool DifferencesOnly
    {
        get => _differencesOnly;
        set
        {
            if (CountPageBlocked()) return;
            if (SetProperty(ref _differencesOnly, value))
            {
                ReloadSheet();
            }
        }
    }

    public StockTakeLine? SelectedLine
    {
        get => _selectedLine;
        set
        {
            if (_postingInProgress || !_posting.Ready || (_countIntent is not null && value?.Id != _countIntent.LineId))
            {
                OnPropertyChanged(nameof(SelectedLine));
                return;
            }
            if (SetProperty(ref _selectedLine, value))
            {
                OnPropertyChanged(nameof(SelectedCaption));
                OnPropertyChanged(nameof(ReviewedCountCaption));
                OnPropertyChanged(nameof(CountedAtLabel));
            }
        }
    }

    public string SelectedCaption => _selectedLine is null
        ? "Pick a row on the sheet first."
        : _selectedLine.ProductName + " · " + _selectedLine.WhereLabel
          + " · book " + _selectedLine.BookLabel
          + " · " + (_selectedLine.CountEdit?.PackLabel ?? "Review row before counting")
          + (_selectedLine.CountEdit?.WholeOnly == true ? " · whole units only" : string.Empty);

    public string ReviewedCountCaption => _selectedLine?.CountEdit is { } edit
        ? "Stored count: " + (edit.CountedQtyBase.HasValue ? Qty.Format(edit.CountedQtyBase.Value) : "not counted")
          + " · Stored note: " + (edit.Note ?? "none")
        : "Review this row before editing.";

    public string SessionCaption => _session is null
        ? (_emptyReviewVerified ? "No stock-take yet." : "Stock-take review not verified. Refresh to check.")
        : _session.Code + " · " + _session.StatusLabel + " · " + _session.ProgressLabel;

    public string SummaryCaption => _session is null
        ? string.Empty
        : "Shortage at cost: " + _session.ShortLabel + "   ·   Extra at cost: " + _session.ExtraLabel;

    public bool IsOpen => _session?.IsOpen == true;

    public string CountedAtLabel => _selectedLine is null ? string.Empty : _selectedLine.CountedByLabel;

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

    public void Load()
    {
        if (CountPageBlocked()) return;
        _postingInProgress = true;
        try
        {
            _reviewReady = false;
            _sessionEdit = null;
            _emptyReviewVerified = false;
            OnPropertyChanged(nameof(EmptyHint));
            OnPropertyChanged(nameof(SessionCaption));
            var id = _cancelIntentSessionId ?? _openNoteSessionId ?? _session?.Id ?? _reviewSessionId;
            var loaded = _services.StockTake.LoadReview(_user, id);
            if (!loaded.Ok || loaded.Value is null)
            {
                SetStatus(loaded.Error ?? "The review failed. Input kept; Refresh must succeed before posting.", true);
                return;
            }
            var review = loaded.Value;
            History.Clear();
            foreach (var row in review.History) History.Add(row);
            if (review.Current is null)
            {
                InvalidateSessionView();
                SetStatus("No stock-take sessions yet. Your typed input is kept.", false);
                _emptyReviewVerified = true; // Only a complete successful empty review may claim empty.
                RaiseSession();
                return;
            }
            _foundProduct = null;
            Found.Clear();
            AdoptSessionEdit(review.Current);
            OnPropertyChanged(nameof(FoundProduct));
            SetStatus("Session reviewed. Check this sheet before a NEW Count, Cancel or Apply attempt. Input kept.", false);
        }
        catch (Exception exception)
        {
            _reviewReady = false;
            _sessionEdit = null;
            _emptyReviewVerified = false;
            _services.Log.Error("The stock-take review could not finish.", exception);
            SetStatus("The review could not finish. Keep your input and verify before changing the session.", true);
            OnPropertyChanged(nameof(EmptyHint));
            OnPropertyChanged(nameof(SessionCaption));
        }
        finally { _postingInProgress = false; }
    }

    /// <summary>
    /// Opens the exact open session and counted line carried by a Stock Take mismatch alert.
    /// It never falls back to another line or another open/newest session if the selected evidence has changed.
    /// </summary>
    public void OpenAlertedMismatch(int sessionId, int stockTakeLineId, int productId)
    {
        if (sessionId <= 0 || stockTakeLineId <= 0 || productId <= 0)
        {
            SetStatus("This mismatch no longer identifies its exact open Stock Take line. Refresh Alerts.", true);
            return;
        }

        if (CountPageBlocked()) return;
        if ((_openNoteSessionId.HasValue && _openNoteSessionId != sessionId)
            || (_cancelIntentSessionId.HasValue && _cancelIntentSessionId != sessionId))
        {
            SetStatus("Finish or clear the note/reason pinned to the other Stock Take before opening this mismatch.", true);
            return;
        }

        _postingInProgress = true;
        try
        {
            _reviewReady = false;
            _sessionEdit = null;
            _emptyReviewVerified = false;
            _reviewSessionId = sessionId;
            InvalidateSessionView();

            var loaded = _services.StockTake.LoadReview(_user, sessionId);
            if (!loaded.Ok || loaded.Value?.Current is null)
            {
                SetStatus((loaded.Error ?? "The selected Stock Take session was not found.")
                          + " No other session was substituted; refresh Alerts and verify the mismatch.", true);
                return;
            }

            var review = loaded.Value!;
            var form = review.Current!;
            var session = form.Session;
            if (!session.IsOpen)
            {
                SetStatus("This Stock Take is no longer open. No other session was substituted; refresh Alerts.", true);
                return;
            }

            var targetLine = form.Lines.FirstOrDefault(line => line.Id == stockTakeLineId
                && line.ProductId == productId
                && line.CountedQtyBase is not null
                && line.DiffQtyBase is { } difference
                && Math.Abs(difference) > AlertService.StockMismatchThreshold);
            if (targetLine is null)
            {
                SetStatus("This exact counted line no longer exceeds the mismatch threshold. Refresh Alerts and review the exact session.", true);
                return;
            }

            History.Clear();
            foreach (var row in review.History) History.Add(row);
            _foundProduct = null;
            Found.Clear();
            OnPropertyChanged(nameof(FoundProduct));
            AdoptSessionEdit(form, targetLine.Id);
            SetStatus("Opened " + session.Code + " on " + targetLine.ProductName
                      + " · " + targetLine.WhereLabel + " to review the counted mismatch. No stock was changed.", false);
        }
        catch (Exception exception)
        {
            _reviewReady = false;
            _sessionEdit = null;
            _services.Log.Error("The Stock Take mismatch destination could not be loaded.", exception);
            SetStatus("The selected Stock Take mismatch could not be reviewed. Refresh Alerts; no other session was selected.", true);
            OnPropertyChanged(nameof(EmptyHint));
            OnPropertyChanged(nameof(SessionCaption));
        }
        finally { _postingInProgress = false; }
    }

    private void PrintWindows()
    {
        if (CountPageBlocked() || !RequireReviewedSession()) return;
        if (_session is not { } session) { SetStatus("Open a stock-take session first.", true); return; }
        var sessionId = session.Id;
        var differencesOnly = DifferencesOnly;
        _postingInProgress = true;
        try
        {
            var built = _services.StockTake.BuildSheetDocument(sessionId, _user, differencesOnly);
            if (!built.Ok || built.Value is null)
            {
                SetStatus((built.Error ?? "The sheet could not be rebuilt.") + " Input kept.", true);
                return;
            }
            PrintPreviewDoor.Show(_services, built.Value, () => _services.StockTake.BuildSheetDocument(sessionId, _user, differencesOnly));
            SetStatus("Print preview closed. Input kept.", false);
        }
        finally { _postingInProgress = false; }
    }

    private void ReloadSheet()
    {
        if (CountPageBlocked()) return;
        if (_session is null) { InvalidateSessionView(); return; }
        _postingInProgress = true;
        try
        {
            _reviewReady = false;
            _sessionEdit = null;
            var loaded = _services.StockTake.LoadSessionEdit(_user, _session.Id);
            if (!loaded.Ok || loaded.Value is null)
            {
                SetStatus(loaded.Error ?? "The sheet could not be verified. Keep your input.", true);
                return;
            }
            AdoptSessionEdit(loaded.Value, _selectedLine?.Id);
            SetStatus("Sheet reviewed. Input kept; check it before posting.", false);
        }
        catch (Exception exception)
        {
            _reviewReady = false;
            _sessionEdit = null;
            _services.Log.Error("The sheet review could not finish.", exception);
            SetStatus("The sheet review could not finish. Verify before changing this session.", true);
        }
        finally { _postingInProgress = false; }
    }

    private void InvalidateSessionView()
    {
        _emptyReviewVerified = false;
        _reviewReady = false;
        _sessionEdit = null;
        _session = null;
        _selectedLine = null;
        Lines.Clear();
        Found.Clear();
        _foundProduct = null;
        OnPropertyChanged(nameof(SelectedLine));
        OnPropertyChanged(nameof(FoundProduct));
        RaiseSession();
    }

    private void AdoptSessionEdit(StockTakeSessionEditForm saved, int? selectedLineId = null)
    {
        _emptyReviewVerified = false;
        _reviewReady = false;
        _reviewSessionId = saved.SessionId;
        var session = saved.Session;
        var rows = saved.Lines;
        var selected = selectedLineId ?? saved.SavedLineId;
        _session = session;
        _sessionEdit = saved;
        // Photos are display-only enrichment, never proof of this write or part of its CAS.
        var covers = _services.Photos.CoversFor(_user, PhotoEntity.Product, rows.Select(row => row.ProductId));
        _selectedLine = null;
        Lines.Clear();
        foreach (var row in rows)
        {
            row.PhotoPath = covers.TryGetValue(row.ProductId, out var path) ? path : null;
            if (!DifferencesOnly || row.Id == selected || row.HasDifference
                || (!row.IsCounted && Math.Abs(row.SystemQtyBase) > 0.0005)) Lines.Add(row);
        }
        _selectedLine = Lines.FirstOrDefault(row => row.Id == selected)
            ?? Lines.FirstOrDefault(row => !row.IsCounted) ?? Lines.FirstOrDefault();
        var old = History.FirstOrDefault(row => row.Id == session.Id);
        if (old is null) History.Insert(0, session);
        else History[History.IndexOf(old)] = session;
        OnPropertyChanged(nameof(SelectedLine));
        RaiseSession();
        _reviewReady = true;
    }

    private bool RequireReviewedSession()
    {
        if (_reviewReady) return true;
        SetStatus("The full session review did not finish. Input kept; explicitly Refresh before posting.", true);
        return false;
    }

    /// <summary>Prepare the current stored sheet as one read snapshot, not the exact earlier
    /// screen/Apply receipt. Printing is a local read action; it never resets a posting guard.</summary>
    private void PrintSheet()
    {
        if (CountPageBlocked()) return;
        if (!RequireReviewedSession()) return;
        var session = _session;
        if (session is null)
        {
            SetStatus("Open a stock-take session first.", true);
            return;
        }

        _postingInProgress = true;
        try
        {
            var sessionId = session.Id;
            var code = session.Code;
            var differencesOnly = DifferencesOnly;
            var document = _services.StockTake.BuildSheetDocument(sessionId, _user, differencesOnly);
            if (!document.Ok || document.Value is null)
            {
                SetStatus(document.Error ?? "The sheet could not be prepared. Input kept.", true);
                return;
            }

            // Document preparation/snapshot has ended before the external printer call.
            var printed = _services.Printer.Print(document.Value);
            SetStatus(printed.Ok
                ? "Prepared stock-take snapshot sent to the printer (" + code + "). Input kept."
                : "The printer did not answer: " + printed.Error, !printed.Ok);
        }
        catch (Exception exception)
        {
            _services.Log.Error("The stock-take print action could not finish.", exception);
            SetStatus("Printing could not finish. Input kept; check the printer before printing again.", true);
        }
        finally { _postingInProgress = false; }
    }

    private void RaiseSession()
    {
        OnPropertyChanged(nameof(EmptyHint));
        OnPropertyChanged(nameof(SessionCaption));
        OnPropertyChanged(nameof(SummaryCaption));
        OnPropertyChanged(nameof(IsOpen));
        OnPropertyChanged(nameof(SelectedCaption));
        OnPropertyChanged(nameof(CountedAtLabel));
        OnPropertyChanged(nameof(ReviewedCountCaption));
    }

    private void OpenSession() => RunPosting(OpenSessionOnce);

    private void OpenSessionOnce()
    {
        if (PinnedCountBlocksSession()) return;
        var room = Room;
        var note = OpenNote;
        var result = _services.StockTake.OpenChecked(_user, room, null, note);
        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The opening result is unconfirmed. Verify history before repeating it.", true);
            return;
        }
        _posting.AcknowledgeCommit();
        var saved = result.StockTakeSessionEdit ?? throw new InvalidOperationException("Acknowledged Open has no receipt.");
        if (result.Value is null || saved.SessionId != result.Value.Id)
            throw new InvalidOperationException("Open receipt has the wrong session.");
        _sessionEdit = saved; // Retain the acknowledged receipt before consuming input/callbacks.
        _room = string.Empty;
        _openNote = string.Empty;
        _openNoteSessionId = null;
        _foundProduct = null;
        AdoptSessionEdit(saved);
        Found.Clear();
        OnPropertyChanged(nameof(Room));
        OnPropertyChanged(nameof(OpenNote));
        OnPropertyChanged(nameof(FoundProduct));
        SetStatus("SAVED. " + saved.Session.Code + " opened. Count the shelves; this is the returned session.", false);
        _posting.CompleteReset();
    }

    private bool PinnedCountBlocksSession()
    {
        if (_countIntent is null) return false;
        SetStatus("Finish the pinned count first. Your typed count has not moved to another row.", true);
        return true;
    }

    private bool CountPageBlocked()
    {
        if (_postingInProgress && _posting.Ready)
        {
            SetStatus("The current row action is still finishing. Keep your input.", true);
            return true;
        }
        if (_postingInProgress || !_posting.Ready)
        {
            SetStatus(_posting.WasAcknowledged
                ? "SAVED. The earlier change could not finish. Verify the sheet/history before reopening; do not repeat it."
                : "The earlier change is unconfirmed. Verify the sheet/history before reopening; do not retry.", true);
            return true;
        }
        if (_countIntent is not null)
        {
            SetStatus("Your count is pinned to this row. Save/Clear it or use Review this row; Refresh will not silently rebase it.", true);
            return true;
        }
        return false;
    }

    private void Count() => RunPosting(() => EditCount(false));
    private void ClearCount() => RunPosting(() => EditCount(true));

    private void EditCount(bool clear)
    {
        if (!RequireReviewedSession()) return;
        var selected = _selectedLine;
        var form = _countIntent ?? selected?.CountEdit;
        if (selected is null || form is null || selected.Id != form.LineId || _session?.Id != form.SessionId)
        {
            SetStatus("Select and review an open row before changing its count.", true);
            return;
        }
        var typedQty = QtyText;
        var typedUnit = Unit;
        var typedNote = LineNote;
        double qty = 0;
        if (!clear && (!Qty.TryParse(typedQty, out qty) || qty < 0))
        {
            SetStatus("Type the number you counted (0 is allowed, letters are not).", true);
            return;
        }
        _countIntent = form;
        var result = clear
            ? _services.StockTake.ClearCountChecked(_user, form.LineId, form.EditVersion)
            : _services.StockTake.CountChecked(_user, form.LineId, qty, typedUnit, typedNote, form.EditVersion);
        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The count result is unconfirmed. Verify before retrying.", true);
            return;
        }
        _posting.AcknowledgeCommit();
        var saved = result.StockTakeCountEdit ?? throw new InvalidOperationException("Acknowledged count has no exact receipt.");
        if (saved.LineId != form.LineId || saved.SessionId != form.SessionId)
            throw new InvalidOperationException("Acknowledged count receipt does not match pinned intent.");
        // Consume only after acknowledgement, before any property/collection callback can fail.
        _qtyText = string.Empty;
        _lineNote = string.Empty;
        _countIntent = null;
        _sessionEdit = null; // Row receipt is not a fresh full-sheet Apply/Cancel review.
        AdoptCountEdit(saved);
        OnPropertyChanged(nameof(QtyText));
        OnPropertyChanged(nameof(LineNote));
        SetStatus((clear ? "SAVED. Count cleared - not counted, not zero." : "SAVED. " + saved.ProductName + " counted.")
            + " Refresh the full sheet before Cancel or Apply.", false);
        _posting.CompleteReset();
    }

    private void ReviewCount() => RunCountReview(ReviewCountCore);

    private void ReviewCountCore()
    {
        var id = _countIntent?.LineId ?? _selectedLine?.Id;
        if (!id.HasValue) { SetStatus("Pick a row first.", true); return; }
        if (!_reviewReady)
        {
            // A partial page handoff must be explicitly repaired, on the SAME row, without losing typing.
            var sessionId = _countIntent?.SessionId ?? _session?.Id ?? _reviewSessionId;
            if (!sessionId.HasValue) { SetStatus("Refresh the session first. Input kept.", true); return; }
            _sessionEdit = null;
            var full = _services.StockTake.LoadSessionEdit(_user, sessionId.Value);
            if (!full.Ok || full.Value is null) { SetStatus(full.Error ?? "The full review failed. Input kept.", true); return; }
            var editor = full.Value.Lines.SingleOrDefault(row => row.Id == id.Value)?.CountEdit;
            AdoptSessionEdit(full.Value, id.Value);
            if (editor is null) { SetStatus("This row is no longer open for counting. Input kept; verify the closed sheet.", true); return; }
            _countIntent = editor;
            SetStatus("Full sheet and this row reviewed. Typed input kept; check it before a NEW Save/Clear.", true);
            return;
        }
        var loaded = _services.StockTake.LoadCountEdit(_user, id.Value);
        if (!loaded.Ok || loaded.Value is null)
        {
            SetStatus(loaded.Error ?? "The latest row could not be reviewed. Your input is retained.", true);
            return;
        }
        // Explicit review alone may replace the baseline. Keep the typed count on this SAME row.
        _countIntent = loaded.Value;
        AdoptCountEdit(loaded.Value);
        SetStatus("Latest row loaded. Typed input kept on this row. Check count and pack above before a NEW Save/Clear attempt.", true);
    }

    private void DiscardCount() => RunCountReview(DiscardCountCore);

    private void DiscardCountCore()
    {
        _countIntent = null;
        _qtyText = string.Empty;
        _lineNote = string.Empty;
        OnPropertyChanged(nameof(QtyText));
        OnPropertyChanged(nameof(LineNote));
        SetStatus("Typed count discarded locally. Stored counts are unchanged. Refresh for the latest sheet.", false);
    }

    private void RunCountReview(Action action)
    {
        if (_postingInProgress || !_posting.Ready) { CountPageBlocked(); return; }
        _postingInProgress = true;
        try { action(); }
        catch (Exception exception)
        {
            _reviewReady = false;
            _sessionEdit = null;
            _services.Log.Error("The local count review could not finish.", exception);
            SetStatus("The row review could not finish. No count was posted by this review; keep your input and review again.", true);
        }
        finally { _postingInProgress = false; }
    }

    private void AdoptCountEdit(StockTakeCountEditForm saved)
    {
        var row = Lines.Single(line => line.Id == saved.LineId);
        if (_session?.Id != saved.SessionId) throw new InvalidOperationException("Count receipt is for another session.");
        row.ProductName = saved.ProductName;
        row.CountedQtyBase = saved.CountedQtyBase; row.QtyEntered = saved.QtyEntered;
        row.UnitEntered = saved.UnitEntered; row.Note = saved.Note; row.CountedAt = saved.CountedAt;
        row.CountedBy = saved.CountedBy; row.DiffQtyBase = saved.DiffQtyBase;
        row.ValuePaisa = saved.ValuePaisa; row.CostKnown = saved.CostKnown; row.CountEdit = saved;
        _session.CountedLines = saved.CountedLines; _session.TotalLines = saved.TotalLines;
        _session.DiffCount = saved.DiffCount; _session.CostKnown = saved.CostKnown;
        _session.ShortPaisa = saved.ShortPaisa; _session.ExtraPaisa = saved.ExtraPaisa;
        var index = Lines.IndexOf(row);
        Lines[index] = row;
        _selectedLine = row;
        OnPropertyChanged(nameof(SelectedLine));
        RaiseSession();
    }

    private void Apply() => RunPosting(ApplyOnce);

    private void ApplyOnce()
    {
        if (PinnedCountBlocksSession()) return;
        if (!RequireReviewedSession()) return;
        var form = _sessionEdit;
        var note = OpenNote;
        if (form?.ApplyVersion is null || _session?.Id != form.SessionId)
        {
            SetStatus("Explicitly Refresh and review this open sheet before Apply. Input kept.", true);
            return;
        }
        if (!string.IsNullOrWhiteSpace(note) && _openNoteSessionId != form.SessionId)
        {
            SetStatus("This note was not entered for the reviewed session. Keep it for Open, or clear/re-enter it for this Apply.", true);
            return;
        }
        var result = _services.StockTake.ApplyChecked(_user, form.SessionId, note, form.ApplyVersion);
        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The Apply result is unconfirmed. Verify history before repeating it.", true);
            return;
        }
        _posting.AcknowledgeCommit();
        if (result.Value is null) throw new InvalidOperationException("Acknowledged Apply has no result.");
        var saved = result.StockTakeApply ?? throw new InvalidOperationException("Acknowledged Apply has no exact receipt.");
        if (saved.SessionId != form.SessionId || !saved.Session.IsApplied)
            throw new InvalidOperationException("Apply receipt does not match the pinned session.");
        _appliedReceipt = saved; // Retain before consuming ONLY this pinned Apply note or calling UI code.
        var applied = saved.Session;
        _openNote = string.Empty;
        _openNoteSessionId = null;
        _foundProduct = null;
        AdoptSessionEdit(saved.Sheet);
        Found.Clear();
        OnPropertyChanged(nameof(OpenNote));
        OnPropertyChanged(nameof(FoundProduct));
        OnPropertyChanged(nameof(AppliedReceiptCaption));
        var message = "SAVED. " + applied.Code + " applied: " + applied.DiffCount + " difference(s), short "
                      + applied.ShortLabel + ", extra " + applied.ExtraLabel + ".";
        SetStatus(message + (saved.Warnings.Count > 0 ? " " + string.Join(" ", saved.Warnings) : string.Empty), saved.Warnings.Count > 0);
        _posting.CompleteReset(); // LAST: status/property/collection callbacks cannot release the guard early.
    }

    private void Cancel() => RunPosting(CancelOnce);

    private void CancelOnce()
    {
        if (PinnedCountBlocksSession()) return;
        if (!RequireReviewedSession()) return;
        var form = _sessionEdit;
        var reason = CancelReason;
        if (form is null || _session?.Id != form.SessionId
            || (_cancelIntentSessionId.HasValue && _cancelIntentSessionId != form.SessionId))
        {
            SetStatus("Refresh and review the session before cancelling. Your reason is kept.", true);
            return;
        }
        var result = _services.StockTake.CancelChecked(_user, form.SessionId, reason, form.EditVersion);
        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The cancellation result is unconfirmed. Verify history before retrying.", true);
            return;
        }
        _posting.AcknowledgeCommit();
        var saved = result.StockTakeSessionEdit ?? throw new InvalidOperationException("Acknowledged Cancel has no receipt.");
        if (saved.SessionId != form.SessionId || saved.Session.Status != "cancelled")
            throw new InvalidOperationException("Cancel receipt does not match the pinned session.");
        _sessionEdit = saved;
        _cancelIntentSessionId = null;
        _cancelReason = string.Empty;
        _foundProduct = null;
        AdoptSessionEdit(saved);
        Found.Clear();
        OnPropertyChanged(nameof(CancelReason));
        OnPropertyChanged(nameof(FoundProduct));
        SetStatus("SAVED. " + saved.Session.Code + " cancelled. Nothing in stock changed. Counts remain in this closed sheet.", false);
        _posting.CompleteReset();
    }

    private void SearchFound()
    {
        if (CountPageBlocked()) return;
        if (!RequireReviewedSession()) return;
        // Same local read-handoff exclusion as Load: callbacks cannot post a partial candidate list.
        _postingInProgress = true;
        _foundSearchReady = false;
        _foundProduct = null;
        try
        {
            Found.Clear();
            OnPropertyChanged(nameof(FoundProduct));
            if (_session is null || !_session.IsOpen)
            {
                SetStatus("Open a stock-take first. Closed sheets cannot add Found medicines.", true);
                return;
            }
            var sessionId = _session.Id;
            var text = FoundText;
            var result = _services.StockTake.LoadFound(_user, sessionId, text);
            if (!result.Ok || result.Value is null)
            {
                SetStatus(result.Error ?? "The Found search failed. Input kept; search again before Add.", true);
                return;
            }
            foreach (var product in result.Value)
            {
                product.PhotoPath = _services.Photos.CoverPath(product.PhotoFileName);
                Found.Add(product);
            }
            SetStatus(Found.Count == 0
                ? "No eligible medicine matches: Found requires no batch history and this session's scope."
                : Found.Count + " eligible medicine(s) - pick one and press Add.", false);
            _foundSearchReady = true; // Only after every collection/property/status callback finished.
        }
        catch (Exception exception)
        {
            _foundSearchReady = false;
            _foundProduct = null;
            _services.Log.Error("The Found search display could not finish.", exception);
            SetStatus("The Found search did not finish. Input kept; search again before Add.", true);
        }
        finally { _postingInProgress = false; }
    }

    private void AddFound() => RunPosting(AddFoundOnce);

    private void AddFoundOnce()
    {
        if (PinnedCountBlocksSession()) return;
        if (!RequireReviewedSession()) return;
        var sessionId = _session?.Id;
        var selected = FoundProduct;
        if (!_foundSearchReady || _session is not { IsOpen: true } || !sessionId.HasValue
            || selected is null || !Found.Contains(selected) || selected.EditVersion is null)
        {
            SetStatus("Search again and pick a medicine for this session first.", true);
            return;
        }
        var productId = selected.Id;
        var expected = selected.EditVersion;
        var result = _services.StockTake.AddFoundChecked(_user, sessionId.Value, productId, expected);
        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The Add result is unconfirmed. Verify the sheet before retrying.", true);
            return;
        }
        _posting.AcknowledgeCommit();
        var saved = result.StockTakeSessionEdit ?? throw new InvalidOperationException("Acknowledged Add has no receipt.");
        if (saved.SessionId != sessionId.Value || !saved.SavedLineId.HasValue
            || !saved.Lines.Any(row => row.Id == saved.SavedLineId && row.ProductId == productId && row.BatchId is null))
            throw new InvalidOperationException("Add receipt does not match the pinned medicine/session.");
        _sessionEdit = saved;
        _foundProduct = null;
        _foundText = string.Empty;
        AdoptSessionEdit(saved, saved.SavedLineId);
        Found.Clear();
        OnPropertyChanged(nameof(FoundProduct));
        OnPropertyChanged(nameof(FoundText));
        SetStatus("SAVED. Medicine added to " + saved.Session.Code + "; the returned row is selected. Count it before Apply.", false);
        _posting.CompleteReset();
    }

    private void RunPosting(Action action)
    {
        if (_postingInProgress) return;
        if (!_posting.TryBegin())
        {
            SetStatus(_posting.WasAcknowledged
                ? "SAVED. The earlier entry could not finish resetting. Do not post it again; verify history, then reopen the page."
                : "The earlier posting outcome is unconfirmed. Verify history before retrying; reopen the page only after verification.", true);
            return;
        }
        _emptyReviewVerified = false; // A posting attempt cannot keep an earlier empty proof current.
        _postingInProgress = true;
        try { action(); }
        catch (Exception exception)
        {
            _posting.ObserveException();
            _services.Log.Error("Posting or its result cleanup failed; verify history before reuse.", exception);
            SetStatus(_posting.WasAcknowledged
                ? "SAVED. The entry was stored, but its page could not finish. Do not post it again; verify history, then reopen the page."
                : "The posting outcome could not be confirmed. Check history before retrying; do not create another copy.", true);
        }
        finally
        {
            // A normal validation return before any service call is safe, not an unknown commit.
            if (_posting.InFlight) _posting.CancelBeforeWrite();
            _postingInProgress = false;
        }
    }

    private void SetStatus(string message, bool isError)
    {
        StatusText = message;
        IsStatusError = isError;
        OnPropertyChanged(nameof(EmptyHint));
        OnPropertyChanged(nameof(SessionCaption));
    }
}
