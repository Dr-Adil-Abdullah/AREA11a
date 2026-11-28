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

    private string _room = string.Empty;
    private string _openNote = string.Empty;
    private string _qtyText = string.Empty;
    private string _unit = "unit";
    private string _lineNote = string.Empty;
    private string _cancelReason = string.Empty;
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
        set => SetProperty(ref _room, value);
    }

    public string OpenNote
    {
        get => _openNote;
        set => SetProperty(ref _openNote, value);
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
        set => SetProperty(ref _cancelReason, value);
    }

    public string FoundText
    {
        get => _foundText;
        set => SetProperty(ref _foundText, value);
    }

    public Product? FoundProduct
    {
        get => _foundProduct;
        set => SetProperty(ref _foundProduct, value);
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
        var current = _services.StockTake.Current(_user);

        // Keep the same session on screen when it is still the open one.
        _session = current;

        History.Clear();
        foreach (var row in _services.StockTake.History(_user))
        {
            History.Add(row);
        }

        _session = History.FirstOrDefault(row => row.Id == current?.Id);
        Found.Clear();
        FoundProduct = null;
        ReloadSheet();
        RaiseSession();
    }

    private void ReloadSheet()
    {
        if (CountPageBlocked()) return;
        Lines.Clear();

        if (_session is null)
        {
            SelectedLine = null;
            return;
        }

        var sessionId = _session.Id;
        var sheet = _services.StockTake.Sheet(_user, sessionId, DifferencesOnly);

        // Portion 17: one cover query for the whole sheet, then each line takes its own.
        var covers = _services.Photos.CoversFor(_user, PhotoEntity.Product,
            sheet.Select(line => line.ProductId));

        foreach (var line in sheet)
        {
            line.PhotoPath = covers.TryGetValue(line.ProductId, out var path) ? path : null;
            Lines.Add(line);
        }

        // The service has the freshest totals; re-read the session so the labels move with the count.
        var latestHistory = _services.StockTake.History(_user);
        History.Clear();
        foreach (var row in latestHistory) History.Add(row);
        _session = latestHistory.FirstOrDefault(row => row.Id == sessionId);
        if (_session is null)
        {
            Lines.Clear();
            Found.Clear();
            FoundProduct = null;
        }

        SelectedLine = Lines.FirstOrDefault(line => !line.IsCounted)
            ?? Lines.FirstOrDefault(line => line.Id == SelectedLine?.Id)
            ?? Lines.FirstOrDefault();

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

    private void OpenSession()
    {
        if (CountPageBlocked()) return;

        var result = _services.StockTake.Open(_user, Room, null, OpenNote);

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The stock-take could not be opened.", true);
            return;
        }

        var opened = result.Value!;
        Room = string.Empty;
        OpenNote = string.Empty;
        Load();
        SetStatus(opened.Code + " opened - " + opened.TotalLines + " batch(es) frozen. Count the shelves.", false);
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
        OpenNote = string.Empty;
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

    private void Cancel()
    {
        if (CountPageBlocked()) return;
        if (_session is null)
        {
            SetStatus("There is no stock-take to cancel.", true);
            return;
        }

        var result = _services.StockTake.Cancel(_user, _session.Id, CancelReason);

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The stock-take could not be cancelled.", true);
            return;
        }

        CancelReason = string.Empty;
        Load();
        SetStatus("The stock-take was cancelled. Nothing in stock changed.", false);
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

    private void AddFound()
    {
        if (CountPageBlocked()) return;
        if (_session is null || FoundProduct is null)
        {
            SetStatus("Pick a medicine from the list first.", true);
            return;
        }

        var result = _services.StockTake.AddFound(_user, _session.Id, FoundProduct.Id);

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The medicine could not be added to the sheet.", true);
            return;
        }

        var name = FoundProduct.Name;
        FoundProduct = null;
        Found.Clear();
        FoundText = string.Empty;
        ReloadSheet();

        // The new line is the last one added; select it so the owner can type the number at once.
        SelectedLine = Lines.LastOrDefault(line => line.ProductName == name && line.BatchId is null) ?? SelectedLine;
        SetStatus(name + " added to the sheet - it will get a GINTI batch at Apply.", false);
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
