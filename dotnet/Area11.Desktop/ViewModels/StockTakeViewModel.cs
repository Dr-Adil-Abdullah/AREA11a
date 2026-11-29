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
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(History.Count == 0, "Stock-take");

    private readonly AppServices _services;
    private readonly User _user;
    private readonly PostingAttemptGuard _posting = new();
    private bool _postingInProgress;
    private StockTakeCountEditForm? _countIntent;
    private StockTakeSessionEditForm? _sessionEdit;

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
        PrintSheetCommand = new RelayCommand(PrintSheet);

        Load();
    }

    public ObservableCollection<StockTakeLine> Lines { get; } = new();

    public ObservableCollection<StockTakeSession> History { get; } = new();

    public ObservableCollection<Product> Found { get; } = new();

    public IReadOnlyList<string> Units { get; } = new[] { "unit", "strip", "box" };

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
        ? "No stock-take yet."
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
            var current = _services.StockTake.Current(_user);
            // An entered cancellation reason stays tied to the session it was typed against.
            var id = _cancelIntentSessionId ?? current?.Id;
            if (!id.HasValue) { InvalidateSessionView(); return; }
            var loaded = _services.StockTake.LoadSessionEdit(_user, id.Value);
            if (!loaded.Ok || loaded.Value is null)
            {
                InvalidateSessionView();
                SetStatus(loaded.Error ?? "The session could not be verified. Input kept; no new baseline is available.", true);
                return;
            }
            var history = _services.StockTake.History(_user);
            History.Clear();
            foreach (var row in history) History.Add(row);
            _foundProduct = null;
            Found.Clear();
            AdoptSessionEdit(loaded.Value);
            OnPropertyChanged(nameof(FoundProduct));
        }
        catch (Exception exception)
        {
            _sessionEdit = null;
            _services.Log.Error("The stock-take review could not finish.", exception);
            SetStatus("The review could not finish. Keep your input and verify before changing the session.", true);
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
            var loaded = _services.StockTake.LoadSessionEdit(_user, _session.Id);
            if (!loaded.Ok || loaded.Value is null)
            {
                InvalidateSessionView();
                SetStatus(loaded.Error ?? "The sheet could not be verified. Keep your input.", true);
                return;
            }
            AdoptSessionEdit(loaded.Value, _selectedLine?.Id);
        }
        catch (Exception exception)
        {
            _sessionEdit = null;
            _services.Log.Error("The sheet review could not finish.", exception);
            SetStatus("The sheet review could not finish. Verify before changing this session.", true);
        }
        finally { _postingInProgress = false; }
    }

    private void InvalidateSessionView()
    {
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
    }

    /// <summary>
    /// The sheet on paper: book next to counted, differences bolded. Whatever the screen shows is
    /// what prints - with "only differences" ticked, the paper carries only the differences.
    /// </summary>
    private void PrintSheet()
    {
        if (CountPageBlocked()) return;
        if (_session is null)
        {
            SetStatus("Open a stock-take session first.", true);
            return;
        }

        var document = _services.StockTake.BuildSheetDocument(_session.Id, _user, DifferencesOnly);
        if (!document.Ok || document.Value is null)
        {
            SetStatus(document.Error ?? "The sheet could not be prepared.", true);
            return;
        }

        var printed = _services.Printer.Print(document.Value);
        SetStatus(printed.Ok
            ? "Stock-take sheet sent to the printer (" + _session.Code + ")."
            : "The printer did not answer: " + printed.Error, !printed.Ok);
    }

    private void RaiseSession()
    {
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
        AdoptCountEdit(saved);
        OnPropertyChanged(nameof(QtyText));
        OnPropertyChanged(nameof(LineNote));
        SetStatus(clear ? "SAVED. Count cleared - not counted, not zero." : "SAVED. " + saved.ProductName + " counted.", false);
        _posting.CompleteReset();
    }

    private void ReviewCount() => RunCountReview(ReviewCountCore);

    private void ReviewCountCore()
    {
        var id = _countIntent?.LineId ?? _selectedLine?.Id;
        if (!id.HasValue) { SetStatus("Pick a row first.", true); return; }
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
        if (_countIntent is not null)
        {
            SetStatus("Finish the pinned count first. Your typed count has not moved to another row.", true);
            return;
        }
        if (_session is null)
        {
            SetStatus("There is no stock-take to apply.", true);
            return;
        }

        var result = _services.StockTake.Apply(_user, _session.Id, OpenNote);

        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The stock-take could not be applied.", true);
            return;
        }

        _posting.AcknowledgeCommit();
        if (result.Value is null) throw new InvalidOperationException("Acknowledged stock-take has no result.");
        var applied = result.Value;
        _session = null;
        _selectedLine = null;
        _qtyText = string.Empty;
        _lineNote = string.Empty;
        OnPropertyChanged(nameof(QtyText));
        OnPropertyChanged(nameof(LineNote));
        _openNote = string.Empty;
        _sessionEdit = null;
        OnPropertyChanged(nameof(OpenNote));
        Lines.Clear();
        Found.Clear();
        History.Clear();
        RaiseSession();
        _posting.CompleteReset();
        var message = "SAVED. " + applied.Code + " applied: " + applied.DiffCount + " difference(s), short "
                      + applied.ShortLabel + ", extra " + applied.ExtraLabel + ".";

        if (applied.Warnings.Count > 0)
        {
            SetStatus(message + " " + string.Join(" ", applied.Warnings), true);
        }
        else
        {
            SetStatus(message, false);
        }

    }

    private void Cancel() => RunPosting(CancelOnce);

    private void CancelOnce()
    {
        if (PinnedCountBlocksSession()) return;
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
        Found.Clear();

        if (_session is null)
        {
            SetStatus("Open a stock-take first.", true);
            return;
        }

        foreach (var product in _services.StockTake.NotOnSheet(_user, _session.Id, FoundText))
        {
            product.PhotoPath = _services.Photos.CoverPath(product.PhotoFileName);
            Found.Add(product);
        }

        SetStatus(Found.Count == 0
            ? "No other medicine matches that name."
            : Found.Count + " medicine(s) not on the sheet - pick one and press Add.", false);
    }

    private void AddFound() => RunPosting(AddFoundOnce);

    private void AddFoundOnce()
    {
        if (PinnedCountBlocksSession()) return;
        var sessionId = _session?.Id;
        var selected = FoundProduct;
        if (!sessionId.HasValue || selected is null || selected.EditVersion is null)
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
    }
}
