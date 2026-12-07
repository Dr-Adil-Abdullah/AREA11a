using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Area11.Desktop.Views;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// Shift / galla (F-31, Spec 14): open the drawer with a float, work the day, count the cash and
/// close it.
///
/// The screen never computes the expected cash - ShiftService rebuilds it from the history and
/// hands it over. All this page does is show the six lines, take the counted number and repeat the
/// service's verdict: exact, over, or short.
/// </summary>
public sealed class ShiftViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(History.Count == 0, "Shift (galla)");

    private readonly AppServices _services;
    private readonly User _user;

    private bool _hasShift;
    private bool _accessAllowed;
    private bool _canSeePeople;
    private bool _pageLoaded;
    private string _headerText = "The drawer is closed.";
    private string _previousClosingText = string.Empty;
    private string _floatText = "Rs 0";
    private string _cashSalesText = "Rs 0";
    private string _collectionsText = "Rs 0";
    private string _supplierInText = "Rs 0";
    private string _supplierOutText = "Rs 0";
    private string _refundsText = "Rs 0";
    private string _expensesText = "Rs 0";
    private string _drawingsText = "Rs 0";
    private string _expectedText = "Rs 0";
    private string _openFloatText = string.Empty;
    private string _actualText = string.Empty;
    private string _noteText = string.Empty;
    private string _handoverNote = string.Empty;

    /// <summary>
    /// The drawer that was walked away from and is still open (owner's answers 4A/6A). The Shift page
    /// is where it is dealt with: the banner names the person and the money, and the takeover button
    /// appears only for somebody who holds Cash and only while the evidence row exists.
    /// </summary>
    private ShiftLeaveRecord? _leftOpen;

    private string _takeoverCountText = string.Empty;
    private string _statusText = "Open the drawer with the cash you start with.";
    private bool _isStatusError;
    private User? _selectedPerson;
    private string _peopleSummaryText = string.Empty;
    private string _handoverCashText = string.Empty;
    private ShiftHandover? _lastHandover;

    public ShiftViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        WalletsCommand = new RelayCommand(() =>
        {
            if (!CanOpenWallets) return;
            var viewModel = new WalletsViewModel(_services, _user);
            new WalletsWindow(viewModel) { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog();
            Load();
        });
        OpenCommand = new RelayCommand(OpenShift);
        CloseCommand = new RelayCommand(CloseShift);
        HandoverCommand = new RelayCommand(HandOver);
        TakeOverCommand = new RelayCommand(TakeOverDrawer);
        PrintWindowsCommand = new RelayCommand(PrintWindows);
        PrintSlipCommand = new RelayCommand(PrintSlip);
        WhatsAppCommand = new RelayCommand(SendSlipOnWhatsApp);
        RefreshCommand = new RelayCommand(Load);

        Load();
    }

    public ObservableCollection<ShiftMoney> History { get; } = new();

    /// <summary>Portion 14: every difference that needed a reason - stage, numbers, who, why.</summary>
    public ObservableCollection<ShiftDiscrepancy> Discrepancies { get; } = new();

    /// <summary>Everybody who could take the drawer - the signed-in person is not in this list.</summary>
    public ObservableCollection<User> NextPeople { get; } = new();

    /// <summary>Who counted a drawer in the last 30 days and how far each one landed (F-56).</summary>
    public ObservableCollection<ShiftPersonSummary> PeopleSummary { get; } = new();

    public bool CanOpenWallets => _services.Permissions.Can(_user, Modules.PaymentsReconcile)
        && _services.Shifts.CheckAccess(_user).Ok;
    public RelayCommand WalletsCommand { get; }
    public RelayCommand PrintWindowsCommand { get; }

    public RelayCommand OpenCommand { get; }

    public RelayCommand CloseCommand { get; }

    /// <summary>Count the drawer, choose the next person, and print the slip (F-55).</summary>
    public RelayCommand HandoverCommand { get; }

    /// <summary>Takes over a drawer somebody walked away from (answer 4A) - Cash holders only.</summary>
    public RelayCommand TakeOverCommand { get; }

    /// <summary>Print the last handover slip again - the paper gets lost, the record does not.</summary>
    public RelayCommand PrintSlipCommand { get; }

    /// <summary>Portion 12: the handover slip as WhatsApp text plus a PDF the owner attaches by hand.</summary>
    public RelayCommand WhatsAppCommand { get; }

    public RelayCommand RefreshCommand { get; }

    /// <summary>The till is money: the page needs the Cash / shifts permission (owner always has it).</summary>
    public bool CanWork => _accessAllowed;

    public bool IsBlocked => !CanWork;

    /// <summary>
    /// The note a forgotten session left behind (v0.35.0, D-92), or empty. Shown above the drawer
    /// numbers so the person who must count it cannot miss it - and cleared the moment a drawer is
    /// opened, closed or handed over, because then a person has counted the cash.
    /// </summary>
    public string HandoverNote
    {
        get => _handoverNote;
        private set => SetProperty(ref _handoverNote, value);
    }

    public bool HasHandoverNote => _handoverNote.Length > 0;

    /// <summary>The drawer somebody walked away from, or null (answer 4A). Read on every load.</summary>
    public ShiftLeaveRecord? LeftOpen
    {
        get => _leftOpen;
        private set
        {
            if (SetProperty(ref _leftOpen, value))
            {
                OnPropertyChanged(nameof(HasLeftOpenDrawer));
                OnPropertyChanged(nameof(LeftOpenText));
                OnPropertyChanged(nameof(CanTakeOver));
            }
        }
    }

    public bool HasLeftOpenDrawer => _leftOpen is not null;

    /// <summary>One sentence naming the person, the door and the money - the same words the bell uses.</summary>
    public string LeftOpenText => _leftOpen?.SummaryLabel ?? string.Empty;

    /// <summary>
    /// Only a Cash holder who is not the leaving person sees the takeover controls (answer 4A: any
    /// Cash holder). The service checks both again - the button is a door, not the rule.
    /// </summary>
    public bool CanTakeOver => _leftOpen is not null && _leftOpen.UserId != _user.Id && CanWork;

    public string TakeoverCountText
    {
        get => _takeoverCountText;
        set => SetProperty(ref _takeoverCountText, value);
    }

    public bool HasShift
    {
        get => _hasShift;
        private set
        {
            if (SetProperty(ref _hasShift, value))
            {
                OnPropertyChanged(nameof(NoShift));
                OnPropertyChanged(nameof(CanHandover));
            }
        }
    }

    public bool NoShift => !_hasShift;

    /// <summary>The handover card is only useful while a drawer is open.</summary>
    public bool CanHandover => _hasShift && CanWork;

    public User? SelectedPerson
    {
        get => _selectedPerson;
        set => SetProperty(ref _selectedPerson, value);
    }

    /// <summary>What the first person counted - the same number the next shift starts with.</summary>
    public string HandoverCashText
    {
        get => _handoverCashText;
        set => SetProperty(ref _handoverCashText, value);
    }

    public bool HasLastHandover => _lastHandover is not null;

    /// <summary>
    /// "Who was short" is a management question: the owner and a manager see it, a cashier does not,
    /// even when the cashier is allowed to open the till. The service enforces the same rule, so a
    /// hidden card and a refused call can never disagree.
    /// </summary>
    public bool CanSeePeople => _canSeePeople;

    /// <summary>The sentence under the table: how many shifts, how many people, and what it found.</summary>
    public string PeopleSummaryText
    {
        get => _peopleSummaryText;
        private set => SetProperty(ref _peopleSummaryText, value);
    }

    public string PreviousClosingText
    {
        get => _previousClosingText;
        private set => SetProperty(ref _previousClosingText, value);
    }

    public string HeaderText
    {
        get => _headerText;
        private set => SetProperty(ref _headerText, value);
    }

    public string FloatText
    {
        get => _floatText;
        private set => SetProperty(ref _floatText, value);
    }

    public string CashSalesText
    {
        get => _cashSalesText;
        private set => SetProperty(ref _cashSalesText, value);
    }

    public string CollectionsText
    {
        get => _collectionsText;
        private set => SetProperty(ref _collectionsText, value);
    }

    public string SupplierInText
    {
        get => _supplierInText;
        private set => SetProperty(ref _supplierInText, value);
    }

    public string SupplierOutText
    {
        get => _supplierOutText;
        private set => SetProperty(ref _supplierOutText, value);
    }

    public string RefundsText
    {
        get => _refundsText;
        private set => SetProperty(ref _refundsText, value);
    }

    public string ExpensesText
    {
        get => _expensesText;
        private set => SetProperty(ref _expensesText, value);
    }

    public string DrawingsText
    {
        get => _drawingsText;
        private set => SetProperty(ref _drawingsText, value);
    }

    public string ExpectedText
    {
        get => _expectedText;
        private set => SetProperty(ref _expectedText, value);
    }

    public string OpenFloatText
    {
        get => _openFloatText;
        set => SetProperty(ref _openFloatText, value);
    }

    public string ActualText
    {
        get => _actualText;
        set => SetProperty(ref _actualText, value);
    }

    public string NoteText
    {
        get => _noteText;
        set => SetProperty(ref _noteText, value);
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
        _pageLoaded = false;
        var page = _services.Shifts.Page(_user);
        if (!page.Ok || page.Value is null)
        {
            ClearSensitiveData();
            SetStatus(page.Error ?? "The drawer could not be read; its state is unknown.", true);
            return;
        }
        SetAccess(true, page.Value.CanSeePeople);
        HandoverNote = SessionHandover.Read(_services.Settings);

        // Answer 4A: the drawer somebody walked away from, read with the page so the banner and the
        // takeover button appear in the same breath as the drawer's numbers.
        LeftOpen = _services.Shifts.LiveLeaves(_user) is { Ok: true, Value: { } leaves }
            ? leaves.FirstOrDefault()
            : null;
        OnPropertyChanged(nameof(HasHandoverNote));

        var current = page.Value.Current;

        HasShift = current is not null;
        OpenFloatText = string.Empty;

        if (current is null)
        {
            HeaderText = "The drawer is closed. Count the cash you are starting with and open it.";
            FloatText = "Rs 0";
            CashSalesText = "Rs 0";
            CollectionsText = "Rs 0";
            SupplierInText = "Rs 0";
            SupplierOutText = "Rs 0";
            RefundsText = "Rs 0";
            ExpensesText = "Rs 0";
            DrawingsText = "Rs 0";
            ExpectedText = "Rs 0";

            var previous = page.Value.Previous;

            if (previous?.ActualPaisa is long counted)
            {
                OpenFloatText = Money.Edit(counted);
                PreviousClosingText = $"Previous counted closing: {Money.Format(counted)}. " +
                                      "It is filled in below; changing it needs a reason.";
            }
            else
            {
                PreviousClosingText = "No previous counted closing yet. Type the actual opening cash.";
            }
        }
        else
        {
            PreviousClosingText = string.Empty;
            HeaderText = current.HeaderLabel;
            FloatText = current.FloatLabel;
            CashSalesText = current.CashSalesLabel;
            CollectionsText = current.CollectionsLabel;
            SupplierInText = current.SupplierInLabel;
            SupplierOutText = current.SupplierOutLabel;
            RefundsText = current.RefundsLabel;
            ExpensesText = current.ExpensesLabel;
            DrawingsText = current.DrawingsLabel;
            ExpectedText = current.ExpectedLabel;
        }

        LoadPeople();
        LoadPeopleSummary();

        History.Clear();

        foreach (var row in page.Value.History)
        {
            History.Add(row);
        }

        Discrepancies.Clear();

        foreach (var row in page.Value.Discrepancies)
        {
            Discrepancies.Add(row);
        }
        _pageLoaded = true;
    }

    /// <summary>
    /// Current Cash reader gets active other people only. Recipient Cash permission is still
    /// validated by Handover at posting time; appearing here is not proof of eligibility.
    /// </summary>
    public void RefreshPeople()
    {
        var wasAllowed = _accessAllowed;
        if (!UpdateAccess()) return;
        if (!wasAllowed) Load();
        else LoadPeople();
    }

    /// <summary>Exact committed handover artifact, not a newly recomputed drawer balance.
    /// Like the original slip/WhatsApp route, current Cash access is required after the dialog.</summary>
    private void PrintWindows()
    {
        if (!UpdateAccess()) return;
        var handover = _lastHandover;
        if (handover is null) { SetStatus("Hand the drawer over first.", true); return; }
        ServiceResult<ReceiptDocument> BuildFresh()
        {
            var access = _services.Shifts.CheckAccess(_user);
            return !access.Ok
                ? ServiceResult<ReceiptDocument>.Fail(access.Error ?? "Current Cash access is required.")
                : ServiceResult<ReceiptDocument>.Success(_services.HandoverSlips.Build(handover));
        }
        var built = BuildFresh();
        if (!built.Ok || built.Value is null)
        {
            SetStatus(built.Error ?? "The handover slip could not be rebuilt.", true);
            return;
        }
        PrintPreviewDoor.Show(_services, built.Value, BuildFresh);
        SetStatus("Print preview closed.", false);
    }

    private void LoadPeople()
    {
        var keeper = SelectedPerson?.Id;
        var people = _services.Auth.ListHandoverPeople(_user);

        NextPeople.Clear();

        if (people.Ok && people.Value is not null)
        {
            foreach (var person in people.Value)
            {
                if (person.Active && person.Id != _user.Id)
                {
                    NextPeople.Add(person);
                }
            }
        }

        SelectedPerson = NextPeople.FirstOrDefault(person => person.Id == keeper) ?? NextPeople.FirstOrDefault();
    }

    /// <summary>
    /// Reads the per-person report (F-56). The page stays usable when the answer is a refusal: the
    /// list is emptied and the sentence says who may look, because an empty table with no reason
    /// reads like "nobody was ever short".
    /// </summary>
    private void LoadPeopleSummary()
    {
        PeopleSummary.Clear();

        if (!CanSeePeople)
        {
            PeopleSummaryText = "Only the owner or a manager can see who was short on the drawer.";
            return;
        }

        var result = _services.Shifts.ByPerson(_user, 30);

        if (!result.Ok || result.Value is null)
        {
            PeopleSummaryText = result.Error ?? "The shift report could not be read.";
            return;
        }

        var report = result.Value;

        foreach (var person in report.People)
        {
            PeopleSummary.Add(person);
        }

        PeopleSummaryText = report.Sentence;
    }

    private void HandOver()
    {
        if (!UpdateAccess()) return;
        if (SelectedPerson is null)
        {
            SetStatus("Choose who is taking the drawer.", true);
            return;
        }

        if (!Money.TryParse(HandoverCashText, out var rupees) || rupees < 0)
        {
            SetStatus("Count the drawer and type the total cash, for example 12450.", true);
            return;
        }

        // Roman point 1 (owner, 2026-12-03): the numbers first, then the receiver's own password.
        // The snapshot comes from the service, not from this page, so the box shows the same money
        // the handover will move. A read failure never opens the box at all.
        var preview = _services.Shifts.HandoverPreview(_user, SelectedPerson);

        if (!preview.Ok || preview.Value is null)
        {
            SetStatus(preview.Error ?? "The drawer could not be read. Refresh before handing it over.", true);
            return;
        }

        var accept = new HandoverAcceptWindow(_services, preview.Value, SelectedPerson.Name)
        {
            Owner = System.Windows.Application.Current?.MainWindow
        };

        string secret;

        if (accept.ShowDialog() == true && accept.Accepted)
        {
            secret = accept.Secret;
        }
        else
        {
            // A refusal is an answer, so it is written down - never silently dropped (owner's rule).
            // Nothing has moved: no shift closed, no drawer opened, no password asked for. If the row
            // itself cannot be written the sentence says so instead of pretending it was kept.
            var refusal = _services.Shifts.DeclineHandover(_user, SelectedPerson, "The receiver did not accept the drawer.");

            SetStatus(refusal.Ok
                    ? SelectedPerson.Name + " did not accept the drawer. Nothing changed; the refusal is recorded."
                    : SelectedPerson.Name + " did not accept the drawer. Nothing changed, but the refusal could not be recorded: "
                      + (refusal.Error ?? "unknown reason."),
                true);
            return;
        }

        var result = _services.Shifts.Handover(_user, SelectedPerson, Money.ToPaisa(rupees), NoteText, secret);

        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The shift could not be handed over.", true);
            return;
        }

        var handover = result.Value;

        _lastHandover = handover;
        OnPropertyChanged(nameof(HasLastHandover));
        HandoverCashText = string.Empty;
        NoteText = string.Empty;
        SessionHandover.Clear(_services.Settings);
        Load();

        if (!_pageLoaded || !UpdateAccess())
        {
            SetStatus("Handover SAVED, but the drawer page/access could not refresh. Do not hand over again; refresh to check.", true);
            return;
        }

        // The money has already moved, so a printer that is off must not look like a failed
        // handover: the sentence says both things separately.
        var printed = _services.Printer.Print(_services.HandoverSlips.Build(handover));

        SetStatus(printed.Ok
                ? handover.Sentence + " The slip has gone to the printer - both signatures go on it."
                : handover.Sentence + " The slip could not be printed (" + printed.Error
                  + "). The handover is recorded; use Print the slip again.",
            !printed.Ok || !handover.IsExact);
    }

    private void PrintSlip()
    {
        if (!UpdateAccess()) return;
        if (_lastHandover is null)
        {
            SetStatus("Hand the drawer over first - there is no slip to print yet.", true);
            return;
        }

        var printed = _services.Printer.Print(_services.HandoverSlips.Build(_lastHandover));

        SetStatus(printed.Ok
                ? "The handover slip has gone to the printer again."
                : "The slip could not be printed: " + printed.Error,
            !printed.Ok);
    }

    /// <summary>
    /// The handover slip to WhatsApp: the saved in-memory result as text and the same PDF.
    /// Current Cash access is rechecked; this is not a fresh database reconstruction or artifact recall.
    /// </summary>
    private void SendSlipOnWhatsApp()
    {
        if (!UpdateAccess()) return;
        if (_lastHandover is null)
        {
            SetStatus("Hand the drawer over first - there is no slip to send yet.", true);
            return;
        }

        var document = _services.HandoverSlips.Build(_lastHandover);
        var sent = WhatsAppFlow.Send(_services, null, document.PlainText,
            document);
        SetStatus(sent.Message, !sent.Ok);
    }

    private void OpenShift()
    {
        if (!UpdateAccess()) return;
        if (!Money.TryParse(OpenFloatText, out var rupees) || rupees < 0)
        {
            SetStatus("Type the cash you are starting with, for example 5000.", true);
            return;
        }

        var result = _services.Shifts.Open(_user, Money.ToPaisa(rupees), NoteText);

        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The shift could not be opened.", true);
            return;
        }

        OpenFloatText = string.Empty;
        NoteText = string.Empty;
        SessionHandover.Clear(_services.Settings);
        Load();

        SetStatus(_pageLoaded ? "Shift opened with " + result.Value.FloatLabel + "."
            : "Opening SAVED, but the drawer page could not refresh. Do not open again; refresh to check.", !_pageLoaded);
    }

    /// <summary>
    /// Takes over the drawer somebody walked away from (owner's answer 4A). The count is mandatory
    /// here for the same reason it is mandatory in the leave box: an empty box is not a count, and
    /// <c>Money.TryParse("")</c> would quietly turn it into zero - "the drawer was empty" is a claim,
    /// not a default.
    /// </summary>
    private void TakeOverDrawer()
    {
        if (!UpdateAccess()) return;

        if (_leftOpen is null)
        {
            SetStatus("There is no drawer to take over.", true);
            return;
        }

        var typed = (TakeoverCountText ?? string.Empty).Trim();

        if (typed.Length == 0)
        {
            SetStatus("Write the count. If the drawer is empty write 0 - an empty box is not a count.", true);
            return;
        }

        if (!Money.TryParse(typed, out var rupees) || rupees < 0)
        {
            SetStatus("Type the cash you counted, for example 500 or 0.", true);
            return;
        }

        var result = _services.Shifts.TakeOver(_user, Money.ToPaisa(rupees), string.Empty);

        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The drawer could not be taken over.", true);
            return;
        }

        var taken = result.Value;
        TakeoverCountText = string.Empty;
        SessionHandover.Clear(_services.Settings);
        Load();

        SetStatus("Drawer " + taken.From.Id + " closed at " + taken.From.ActualLabel + " (" +
                  taken.From.DifferenceLabel + ") and your own drawer " + taken.To.Id + " is open from " +
                  taken.To.FloatLabel + ".", !taken.From.IsExact);
    }

    private void CloseShift()
    {
        if (!UpdateAccess()) return;
        if (!Money.TryParse(ActualText, out var rupees) || rupees < 0)
        {
            SetStatus("Count the drawer and type the total cash, for example 12450.", true);
            return;
        }

        var result = _services.Shifts.Close(_user, Money.ToPaisa(rupees), NoteText);

        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The shift could not be closed.", true);
            return;
        }

        var closed = result.Value;
        ActualText = string.Empty;
        NoteText = string.Empty;
        SessionHandover.Clear(_services.Settings);
        Load();

        SetStatus(_pageLoaded ? "Shift closed. Expected " + closed.ExpectedLabel + ", counted " + closed.ActualLabel
                  + " - " + closed.DifferenceLabel + "."
            : "Closing SAVED, but the drawer page could not refresh. Do not close again; refresh to check.", !_pageLoaded || !closed.IsExact);
    }

    private bool UpdateAccess()
    {
        var access = _services.Shifts.CheckAccess(_user);
        if (!access.Ok)
        {
            SetAccess(false, false);
            ClearSensitiveData();
            SetStatus(access.Error ?? "Current Cash permission is required.", true);
            return false;
        }
        var seniorChanged = _canSeePeople != access.Value;
        SetAccess(true, access.Value);
        if (seniorChanged)
        {
            PeopleSummary.Clear();
            PeopleSummaryText = string.Empty;
            if (CanSeePeople) LoadPeopleSummary();
        }
        return true;
    }

    private void SetAccess(bool allowed, bool senior)
    {
        if (SetProperty(ref _accessAllowed, allowed, nameof(CanWork)))
        {
            OnPropertyChanged(nameof(IsBlocked));
            OnPropertyChanged(nameof(CanHandover));
        }
        SetProperty(ref _canSeePeople, senior, nameof(CanSeePeople));
    }

    private void ClearSensitiveData()
    {
        SetAccess(false, false);
        _pageLoaded = false;
        HasShift = false;
        HeaderText = "Drawer state is not confirmed. Refresh before making changes.";
        PreviousClosingText = string.Empty;
        FloatText = CashSalesText = CollectionsText = SupplierInText = SupplierOutText = RefundsText
            = ExpensesText = DrawingsText = ExpectedText = "hidden";
        OpenFloatText = ActualText = HandoverCashText = string.Empty;
        HandoverNote = string.Empty;
        OnPropertyChanged(nameof(HasHandoverNote));
        History.Clear();
        Discrepancies.Clear();
        NextPeople.Clear();
        SelectedPerson = null;
        PeopleSummary.Clear();
        PeopleSummaryText = string.Empty;
        _lastHandover = null;
        OnPropertyChanged(nameof(HasLastHandover));
        StatusText = string.Empty;
    }

    private void SetStatus(string message, bool isError)
    {
        StatusText = message;
        IsStatusError = isError;
    }
}
