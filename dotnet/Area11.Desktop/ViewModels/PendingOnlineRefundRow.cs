using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>One return-code payout in the pending-wallet queue; the checkbox records operator confirmation.</summary>
public sealed class PendingOnlineRefundRow : ObservableObject
{
    private readonly Func<bool> _canPay;
    private bool _confirmSent;
    private bool _isBusy;
    private string _transactionReferenceText = string.Empty;

    public PendingOnlineRefundRow(PendingOnlineRefund refund, int pendingDays,
        Action<PendingOnlineRefundRow> pay, Func<bool> canPay)
    {
        Refund = refund;
        _canPay = canPay;
        IsOverdue = refund.IsPastPendingDays(pendingDays);
        AgeStatusLabel = IsOverdue
            ? "OVERDUE · " + refund.AgeLabel + " (threshold " + pendingDays + " days)"
            : "Pending · " + refund.AgeLabel;
        PayCommand = new RelayCommand(() => pay(this),
            () => ConfirmSent && !IsBusy && IsReadyToPay && _canPay());
    }

    public PendingOnlineRefund Refund { get; }
    public int ReturnId => Refund.ReturnId;
    public string ReturnCode => Refund.ReturnCode;
    public string SaleCode => Refund.SaleCode;
    public string WalletTag => Refund.WalletLabel;
    public string Date => Refund.Date;
    public string AmountLabel => Refund.AmountLabel;
    public bool IsOverdue { get; }
    public string AgeStatusLabel { get; }
    public bool IsReadyToPay => Refund.IsReadyToPay;
    public string DataWarning => Refund.DataWarning;
    public bool HasDataWarning => !string.IsNullOrWhiteSpace(DataWarning);
    public RelayCommand PayCommand { get; }

    public bool ConfirmSent
    {
        get => _confirmSent;
        set
        {
            if (SetProperty(ref _confirmSent, value))
            {
                OnPropertyChanged(nameof(CanPay));
                PayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanPay));
                PayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string TransactionReferenceText
    {
        get => _transactionReferenceText;
        set => SetProperty(ref _transactionReferenceText, value);
    }

    public bool CanPay => ConfirmSent && !IsBusy && IsReadyToPay;

    public void RefreshCommandState() => PayCommand.RaiseCanExecuteChanged();
}
