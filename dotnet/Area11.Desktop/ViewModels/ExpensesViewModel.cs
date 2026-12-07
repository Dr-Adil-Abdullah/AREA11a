using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// Expenses and owner drawings (F-32). The page that closes the last hole in the drawer: rent, tea,
/// a broken shutter, or money the owner took for himself.
///
/// Two ideas decide the whole screen:
///   • **an expense is not a purchase.** No stock arrives and no supplier's account moves; the money
///     simply leaves the till. That is why this page is separate from Purchases.
///   • **cash and goods are different.** Cash lowers the drawer count; goods lower the shelf at
///     *cost* and leave the drawer alone. The screen shows which one is about to happen.
///
/// No rule lives here: ExpenseService refuses a zero amount, a missing title or a cashier trying to
/// take the owner's money, and warns when the entry cannot reach a drawer count.
/// </summary>
public sealed class ExpensesViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(Rows.Count == 0, "Expenses");

    private readonly AppServices _services;
    private readonly User _user;
    private readonly PostingAttemptGuard _posting = new();
    private bool _postingInProgress;

    /// <summary>Portion 4: durable identities, one per posting flow on this page.</summary>
    private string _expenseOperationId = Guid.NewGuid().ToString("N");
    private string _cashDrawingOperationId = Guid.NewGuid().ToString("N");
    private string _goodsDrawingOperationId = Guid.NewGuid().ToString("N");

    private string _title = string.Empty;
    private string _amountText = string.Empty;
    private string _expenseNote = string.Empty;
    private CategoryOption _category = new("other", "Other");

    private string _drawingKind = "Cash";
    private string _drawingAmountText = string.Empty;
    private string _drawingNote = string.Empty;

    private string _searchText = string.Empty;
    private string _qtyText = string.Empty;
    private string _unit = "unit";
    private string _valuePreview = "Pick a medicine first.";
    private string _stockPreview = string.Empty;
    private Product? _selectedProduct;
    private BatchRow? _selectedBatch;
    private CashOutRow? _selectedRow;

    private string _todayText = "Rs 0";
    private string _statusText = "Type what was spent, or what the owner took, then press Save.";
    private bool _isStatusError;

    public ExpensesViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        DocEditor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Expense, saveWithParent: true);
        DocEditor.LoadNew();

        ManageCategoriesCommand = new RelayCommand(ManageCategories);
        SaveExpenseCommand = new RelayCommand(SaveExpense);
        SaveDrawingCommand = new RelayCommand(SaveDrawing);
        SearchCommand = new RelayCommand(Search);
        RefreshCommand = new RelayCommand(Load);
        PrintWindowsCommand = new RelayCommand(PrintWindows);
        PrintVoucherCommand = new RelayCommand(PrintVoucher);

        Load();
    }

    public ObservableCollection<CashOutRow> Rows { get; } = new();

    public ObservableCollection<Product> Results { get; } = new();

    public ObservableCollection<BatchRow> Batches { get; } = new();

    /// <summary>The shop's own list (running costs, then stock goods); reloaded on every Load.</summary>
    public ObservableCollection<CategoryOption> Categories { get; } = new();

    public bool CanManageCategories => _user.IsOwner;

    public RelayCommand PrintWindowsCommand { get; }

    public RelayCommand ManageCategoriesCommand { get; }

    public IReadOnlyList<string> DrawingKinds { get; } = new[] { "Cash", "Goods" };

    public IReadOnlyList<string> Units { get; } = new[] { "unit", "strip", "box" };

    /// <summary>The owner's own expense questions (Portion 18). Saved with the expense, cleared after it.</summary>
    public CustomFieldsEditorViewModel DocEditor { get; }

    public RelayCommand SaveExpenseCommand { get; }

    public RelayCommand SaveDrawingCommand { get; }

    public RelayCommand SearchCommand { get; }

    public RelayCommand RefreshCommand { get; }

    /// <summary>Portion 11: the picked entry as a printed voucher for the file.</summary>
    public RelayCommand PrintVoucherCommand { get; }

    /// <summary>The entry picked in the "what went out" list; null until the owner picks one.</summary>
    public CashOutRow? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (SetProperty(ref _selectedRow, value))
            {
                OnPropertyChanged(nameof(CanPrintVoucher));
            }
        }
    }

    public bool CanPrintVoucher => SelectedRow is { Kind: not "purchase_paid" };

    /// <summary>
    /// The picked entry on paper - an expense voucher or an owner-drawing slip. The paper is read
    /// back from the database, so it always matches the black box, and printing changes nothing.
    /// </summary>
    private void PrintWindows()
    {
        if (SelectedRow is not { } row) { SetStatus("Pick a saved entry first.", true); return; }
        var kind = row.Kind;
        var id = row.Id;
        var built = _services.CashOut.BuildVoucherDocument(kind, id, _user);
        if (!built.Ok || built.Value is null)
        {
            SetStatus(built.Error ?? "The voucher could not be rebuilt.", true);
            return;
        }
        PrintPreviewDoor.Show(_services, built.Value, () => _services.CashOut.BuildVoucherDocument(kind, id, _user));
        SetStatus("Print preview closed.", false);
    }

    private void PrintVoucher()
    {
        if (SelectedRow is null)
        {
            SetStatus("Pick an entry in the list first.", true);
            return;
        }

        var document = _services.CashOut.BuildVoucherDocument(SelectedRow.Kind, SelectedRow.Id, _user);
        if (!document.Ok || document.Value is null)
        {
            SetStatus(document.Error ?? "The voucher could not be prepared.", true);
            return;
        }

        var printed = _services.Printer.Print(document.Value);
        SetStatus(printed.Ok
            ? "Voucher sent to the printer."
            : "The printer did not answer: " + printed.Error, !printed.Ok);
    }

    /// <summary>Recording an expense is money going out of the till, so it needs the Cash permission.</summary>
    public bool CanRecord => _services.Permissions.Can(_user, Modules.Cash);

    public bool IsNotAllowed => !CanRecord;

    /// <summary>Only the owner may take money or goods out of his own shop (D-42).</summary>
    public bool IsOwner => _user.IsOwner;

    public bool IsCashDrawing => _drawingKind == "Goods" ? false : true;

    public bool IsGoodsDrawing => _drawingKind == "Goods";

    public CategoryOption Category
    {
        get => _category;
        set => SetProperty(ref _category, value);
    }

    private void ManageCategories()
    {
        if (!CanManageCategories)
        {
            return;
        }

        ExpenseCategoryWindowDoor.Show(_services, _user);
        RefreshCategories();
    }

    private void RefreshCategories()
    {
        var keep = Category?.Key ?? "other";
        Categories.Clear();

        foreach (var row in _services.ExpenseCategories.List())
        {
            Categories.Add(new CategoryOption(
                row.Name, ExpenseCategoryService.Label(row.Name) + " (" + row.TypeLabel + ")"));
        }

        Category = Categories.FirstOrDefault(item =>
                string.Equals(item.Key, keep, StringComparison.OrdinalIgnoreCase))
            ?? Categories.FirstOrDefault(item => item.Key == "other")
            ?? Categories.FirstOrDefault()
            ?? new CategoryOption("other", "Other");
    }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string AmountText
    {
        get => _amountText;
        set => SetProperty(ref _amountText, value);
    }

    public string ExpenseNote
    {
        get => _expenseNote;
        set => SetProperty(ref _expenseNote, value);
    }

    public string DrawingKind
    {
        get => _drawingKind;
        set
        {
            if (SetProperty(ref _drawingKind, value))
            {
                OnPropertyChanged(nameof(IsCashDrawing));
                OnPropertyChanged(nameof(IsGoodsDrawing));
            }
        }
    }

    public string DrawingAmountText
    {
        get => _drawingAmountText;
        set => SetProperty(ref _drawingAmountText, value);
    }

    public string DrawingNote
    {
        get => _drawingNote;
        set => SetProperty(ref _drawingNote, value);
    }

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public string QtyText
    {
        get => _qtyText;
        set
        {
            if (SetProperty(ref _qtyText, value))
            {
                RefreshPreview();
            }
        }
    }

    public string Unit
    {
        get => _unit;
        set
        {
            if (SetProperty(ref _unit, value))
            {
                RefreshPreview();
            }
        }
    }

    public Product? SelectedProduct
    {
        get => _selectedProduct;
        set
        {
            if (SetProperty(ref _selectedProduct, value))
            {
                LoadBatches();
            }
        }
    }

    public BatchRow? SelectedBatch
    {
        get => _selectedBatch;
        set
        {
            if (SetProperty(ref _selectedBatch, value))
            {
                RefreshPreview();
            }
        }
    }

    /// <summary>What the medicine is worth at purchase cost - the number that will be recorded.</summary>
    public string ValuePreview
    {
        get => _valuePreview;
        private set => SetProperty(ref _valuePreview, value);
    }

    public string StockPreview
    {
        get => _stockPreview;
        private set => SetProperty(ref _stockPreview, value);
    }

    public string TodayText
    {
        get => _todayText;
        private set => SetProperty(ref _todayText, value);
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

    public void Load()
    {
        RefreshCategories();
        SelectedRow = null;
        Rows.Clear();

        foreach (var row in _services.CashOut.List(_user))
        {
            Rows.Add(row);
        }

        var today = _services.CashOut.Today(_user);
        TodayText = "Today (expenses and drawings only): " + today.CashOutLabel + " (shop " + today.ExpenseLabel
                    + ", owner cash " + today.DrawingLabel + ") · goods taken at cost " + today.GoodsLabel
                    + " · " + today.Entries + " entr" + (today.Entries == 1 ? "y" : "ies");

        OnPropertyChanged(nameof(CanRecord));
        OnPropertyChanged(nameof(IsNotAllowed));
        OnPropertyChanged(nameof(IsOwner));
    }

    private void SaveExpense() => RunPosting(SaveExpenseOnce);

    private void SaveExpenseOnce()
    {
        if (!Money.TryParse(AmountText, out var rupees) || rupees <= 0)
        {
            SetStatus("Type the amount spent, for example 1500.", true);
            return;
        }

        var input = new ExpenseInput
        {
            Category = Category.Key,
            Title = Title,
            AmountPaisa = Money.ToPaisa(rupees),
            Note = ExpenseNote,
            CustomAnswers = DocEditor.AnswerValues().ToDictionary(pair => pair.Key, pair => pair.Value)
        };

        var result = _services.CashOut.AddExpense(_user, input, _expenseOperationId);

        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The expense could not be saved.", true);
            return;
        }

        _posting.AcknowledgeCommit();
        // The committed identity is consumed; the next expense is a fresh request.
        _expenseOperationId = Guid.NewGuid().ToString("N");
        if (result.Value is null) throw new InvalidOperationException("Acknowledged entry has no result.");
        var saved = result.Value;

        Title = string.Empty;
        AmountText = string.Empty;
        ExpenseNote = string.Empty;
        DocEditor.LoadNew();
        if (!DocEditor.LoadedSuccessfully) throw new InvalidOperationException("Saved expense editor could not reset.");

        Load();

        _posting.CompleteReset();
        var message = "SAVED. " + Category.Label + " " + Money.Format(saved.AmountPaisa) + " recorded.";
        SetStatus(saved.HasWarning ? message + " " + saved.WarningText : message, saved.HasWarning);
    }

    private void SaveDrawing()
    {
        if (IsCashDrawing)
        {
            SaveCashDrawing();
            return;
        }

        SaveGoodsDrawing();
    }

    private void SaveCashDrawing() => RunPosting(SaveCashDrawingOnce);

    private void SaveCashDrawingOnce()
    {
        if (!Money.TryParse(DrawingAmountText, out var rupees) || rupees <= 0)
        {
            SetStatus("Type the cash the owner took, for example 2000.", true);
            return;
        }

        var result = _services.CashOut.AddDrawing(_user, new DrawingInput
        {
            Type = "cash",
            AmountPaisa = Money.ToPaisa(rupees),
            Note = DrawingNote
        }, _cashDrawingOperationId);

        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The drawing could not be saved.", true);
            return;
        }

        _posting.AcknowledgeCommit();
        // The committed identity is consumed; the next cash drawing is a fresh request.
        _cashDrawingOperationId = Guid.NewGuid().ToString("N");
        if (result.Value is null) throw new InvalidOperationException("Acknowledged entry has no result.");
        var saved = result.Value;
        DrawingAmountText = string.Empty;
        DrawingNote = string.Empty;

        Load();

        _posting.CompleteReset();
        var message = "SAVED. Owner took " + saved.AmountLabel + " cash.";
        SetStatus(saved.HasWarning ? message + " " + saved.WarningText : message, saved.HasWarning);
    }

    private void SaveGoodsDrawing() => RunPosting(SaveGoodsDrawingOnce);

    private void SaveGoodsDrawingOnce()
    {
        if (SelectedProduct is null)
        {
            SetStatus("Search the medicine and pick it first.", true);
            return;
        }

        if (!Qty.TryParse(QtyText, out var qty) || qty <= 0)
        {
            SetStatus("The quantity must be more than zero.", true);
            return;
        }

        var name = SelectedProduct.Name;

        var result = _services.CashOut.AddDrawing(_user, new DrawingInput
        {
            Type = "goods",
            ProductId = SelectedProduct.Id,
            BatchId = SelectedBatch?.Id,
            QtyEntered = qty,
            Unit = Unit,
            Note = DrawingNote
        }, _goodsDrawingOperationId);

        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The drawing could not be saved.", true);
            return;
        }

        _posting.AcknowledgeCommit();
        // The committed identity is consumed; the next goods drawing is a fresh request.
        _goodsDrawingOperationId = Guid.NewGuid().ToString("N");
        if (result.Value is null) throw new InvalidOperationException("Acknowledged entry has no result.");
        var saved = result.Value;
        QtyText = string.Empty;
        DrawingNote = string.Empty;

        Load();
        LoadBatches();

        _posting.CompleteReset();
        var message = "SAVED. Owner took " + Qty.Format(saved.QtyBase) + " of " + name + ", valued at cost "
                      + saved.AmountLabel + ".";

        SetStatus(saved.HasWarning ? message + " " + saved.WarningText : message, saved.HasWarning);
    }

    private void Search()
    {
        var result = _services.Products.Search(_user, SearchText, purpose: ProductReadPurpose.Expense);

        Results.Clear();

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The medicines could not be searched.", true);
            return;
        }

        foreach (var product in result.Value!.Take(40))
        {
            Results.Add(product);
        }

        SetStatus(Results.Count == 0
            ? "No medicine found with that name."
            : Results.Count + " medicine(s) found - pick one.", false);
    }

    private void LoadBatches()
    {
        Batches.Clear();
        SelectedBatch = null;

        if (SelectedProduct is null)
        {
            RefreshPreview();
            return;
        }

        var result = _services.Stock.Batches(_user, SelectedProduct.Id, ProductReadPurpose.Expense);

        if (result.Ok && result.Value is not null)
        {
            foreach (var batch in result.Value)
            {
                Batches.Add(batch);
            }
        }

        // The nearest expiry first: that is the stock the shop would rather see leave the shelf.
        SelectedBatch = Batches.FirstOrDefault();

        RefreshPreview();
    }

    /// <summary>Reads fresh authorized inputs for the preview; writes nothing.</summary>
    private void RefreshPreview()
    {
        if (SelectedProduct is null)
        {
            ValuePreview = "Pick a medicine first.";
            StockPreview = string.Empty;
            return;
        }

        var prepared = _services.Stock.PrepareBatchCost(_user, SelectedProduct.Id, SelectedBatch?.Id,
            ProductReadPurpose.Expense);
        if (!prepared.Ok || prepared.Value is null)
        {
            ValuePreview = "hidden";
            StockPreview = prepared.Error ?? "Refresh and select the medicine and batch again.";
            return;
        }
        var fresh = prepared.Value;
        var perUnit = Packs.PerUnit(fresh.BoxStrips, fresh.StripTablets, Unit);
        Qty.TryParse(QtyText, out var qty);
        var qtyBase = Calc.ToBase(qty, perUnit);
        var cost = fresh.CostPaisa;

        ValuePreview = Money.Format(Calc.Round(qtyBase * cost)) + " at cost";

        StockPreview = SelectedBatch is null
            ? "No batch on this medicine."
            : "Batch " + SelectedBatch.BatchNo + ": " + Qty.Format(fresh.QtyBase) + " now -> "
              + Qty.Format(fresh.QtyBase - qtyBase) + " after";

        var willGoMinus = SelectedBatch is not null && fresh.QtyBase - qtyBase < 0;

        if (willGoMinus)
        {
            StockPreview += "  (NOT ALLOWED - reduce the quantity or count/receive stock first)";
        }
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

/// <summary>One line of the category drop-down: the key stored in the database and the word on screen.</summary>
public sealed class CategoryOption
{
    public CategoryOption(string key, string label)
    {
        Key = key;
        Label = label;
    }

    public string Key { get; }

    public string Label { get; }

    public override string ToString() => Label;
}
