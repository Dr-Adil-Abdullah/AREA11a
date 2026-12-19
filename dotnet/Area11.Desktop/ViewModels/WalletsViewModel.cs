using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

// empty-page: none - the count and transfer forms remain usable without rows; Message explains the empty wallet list.
public sealed class WalletsViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly User _user;
    private int? _shiftId;
    private string _message = string.Empty;
    private string _count = string.Empty;
    private ShiftWallet? _wallet;
    private OnlineTransferService.TransferInput? _reviewed;
    private bool _verifyTransfer;
    private string _requestId = string.Empty;

    public WalletsViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;
        RefreshCommand = new RelayCommand(Refresh);
        SettleCommand = new RelayCommand(Settle);
        TransferCommand = new RelayCommand(Transfer);
        Refresh();
    }

    public bool HasAccess => _services.Shifts.CheckAccess(_user).Ok && _services.Permissions.Can(_user, Modules.PaymentsReconcile);
    public bool CanTransfer => _user.IsOwner;
    public RelayCommand RefreshCommand { get; }
    public RelayCommand SettleCommand { get; }
    public RelayCommand TransferCommand { get; }
    public IReadOnlyList<ShiftWallet> Wallets { get; private set; } = Array.Empty<ShiftWallet>();
    public IReadOnlyList<string> Tags { get; private set; } = Array.Empty<string>();
    public ShiftWallet? SelectedWallet
    {
        get => _wallet;
        set { if (SetProperty(ref _wallet, value)) { Count = Reason = string.Empty; RealDifference = false; OnPropertyChanged(nameof(RealDifference)); OnPropertyChanged(nameof(Reason)); OnPropertyChanged(nameof(Difference)); } }
    }
    public string Count { get => _count; set { if (SetProperty(ref _count, value)) OnPropertyChanged(nameof(Difference)); } }
    public string Difference => SelectedWallet is { } w && TryAmount(Count, out var counted)
        ? Money.Format(counted - w.MovedPaisa) : "—";
    public string Reason { get; set; } = string.Empty;
    public bool RealDifference { get; set; }
    public string FromTag { get; set; } = OnlineLedgerService.Easypaisa;
    public string ToTag { get; set; } = OnlineLedgerService.JazzCash;
    public string Amount { get; set; } = string.Empty;
    public string Fee { get; set; } = "0";
    public string Message { get => _message; private set => SetProperty(ref _message, value); }
    public string TransferAction => _reviewed is null ? "Review transfer" : "Confirm reviewed transfer";

    private static bool TryAmount(string text, out long paisa)
    {
        paisa = 0;
        if (string.IsNullOrWhiteSpace(text) || !Money.TryParse(text, out var rupees)
            || rupees is < -1_000_000_000_000m or > 1_000_000_000_000m || rupees != decimal.Truncate(rupees * 100) / 100) return false;
        paisa = Money.ToPaisa(rupees);
        return true;
    }

    private void Refresh()
    {
        _reviewed = null;
        OnPropertyChanged(nameof(TransferAction));
        var page = HasAccess ? _services.Shifts.Page(_user, 1) : null;
        var shift = page?.Value?.Current;
        _shiftId = shift?.Id;
        Wallets = shift?.Wallets.ToArray() ?? Array.Empty<ShiftWallet>();
        Tags = HasAccess ? _services.Sales.KnownOnlineTags().Concat(new[] { OnlineLedgerService.Easypaisa,
            OnlineLedgerService.JazzCash, OnlineLedgerService.Bank }).Distinct().ToArray() : Array.Empty<string>();
        SelectedWallet = null;
        OnPropertyChanged(nameof(Wallets));
        OnPropertyChanged(nameof(Tags));
        SelectedWallet = Wallets.FirstOrDefault();
        Message = page?.Error ?? (shift is null ? "An open shift is needed to count wallets." : Wallets.Count == 0 ? "No wallet entries have been recorded yet." : "Compare counted movement with this shift, not with the lifetime balance.");
    }

    private void Settle()
    {
        if (!HasAccess || _shiftId is null || SelectedWallet is not { IsSettled: false } w)
        { Message = "Select an unsettled wallet on an open shift."; return; }
        if (!TryAmount(Count, out var counted)) { Message = "Enter the shift movement you counted in Rs."; return; }
        var result = _services.Shifts.Settle(_user, "online", RealDifference ? "real" : "count", counted,
            Reason, tag: w.Tag, displayedShift: _shiftId, displayedExpected: w.MovedPaisa);
        if (!result.Ok) { Message = result.Error ?? "Check the count before trying again."; return; }
        Refresh();
        Message = "Wallet count saved for " + w.Tag + ".";
    }

    private void Transfer()
    {
        if (!HasAccess || !CanTransfer) return;
        if (_verifyTransfer) { Message = "Verify the previous transfer in both wallets before starting another."; return; }
        if (!TryAmount(Amount, out var amount) || !TryAmount(Fee, out var fee))
        { Message = "Enter an amount and a fee in Rs (0 for no fee)."; return; }
        var move = new OnlineTransferService.TransferInput
        {
            FromTag = FromTag, ToTag = ToTag, AmountPaisa = amount, FeePaisa = fee, ShiftId = _shiftId
        };
        if (_reviewed is null || _reviewed.FromTag != FromTag || _reviewed.ToTag != ToTag ||
            _reviewed.AmountPaisa != amount || _reviewed.FeePaisa != fee)
        {
            var preview = _services.WalletTransfers.Preview(_user, move);
            if (!preview.Ok || preview.Value is not { } p) { Message = preview.Error ?? "Transfer unavailable."; return; }
            _reviewed = move;
            _requestId = Guid.NewGuid().ToString("N");
            Message = $"Move {Money.Format(amount)} from {FromTag} to {ToTag}; fee {Money.Format(fee)}. After: {FromTag} {Money.Format(p.FromBalanceAfterPaisa)}, {ToTag} {Money.Format(p.ToBalanceAfterPaisa)}. Confirm to save.";
            OnPropertyChanged(nameof(TransferAction));
            return;
        }
        var saved = _services.WalletTransfers.Move(_user, _reviewed, _requestId);
        if (!saved.Ok) { _verifyTransfer = !saved.NoCommitConfirmed; Message = saved.Error ?? "Verify the transfer before retrying."; return; }
        Amount = string.Empty;
        OnPropertyChanged(nameof(Amount));
        Refresh();
        Message = "Transfer saved: " + saved.Value?.TransferId;
    }
}
