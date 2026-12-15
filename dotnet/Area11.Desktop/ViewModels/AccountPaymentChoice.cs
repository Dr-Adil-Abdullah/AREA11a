using Area11.Core.Services;

namespace Area11.Desktop.ViewModels;

/// <summary>Which wallet this individual khata transaction uses. Never preselect a wallet for the operator.</summary>
public sealed class AccountPaymentChoice : ObservableObject
{
    private string _method = "cash";
    private string? _wallet;
    private IReadOnlyList<string> _wallets = Array.Empty<string>();

    public AccountPaymentChoice(IReadOnlyList<string> methods, string walletLabel)
    {
        Methods = methods;
        WalletLabel = walletLabel;
    }
    public string WalletLabel { get; }
    public IReadOnlyList<string> Methods { get; }

    public string Method
    {
        get => _method;
        set
        {
            if (!SetProperty(ref _method, value)) return;
            Wallet = null;
            OnPropertyChanged(nameof(IsOnline));
        }
    }
    public bool IsOnline => Method == "online";
    public IReadOnlyList<string> Wallets => _wallets;
    public string? Wallet
    {
        get => _wallet;
        set => SetProperty(ref _wallet, IsOnline && value is not null && Wallets.Contains(value) ? value : null);
    }

    public void Load(IEnumerable<string> shopTags)
    {
        var tags = new[] { OnlineLedgerService.Easypaisa, OnlineLedgerService.JazzCash, OnlineLedgerService.Bank }
            .Concat(shopTags).Where(tag => !string.IsNullOrWhiteSpace(tag)).Select(tag => tag.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal).ToArray();
        if (tags.SequenceEqual(_wallets)) return;
        if (_wallet is not null && !tags.Contains(_wallet)) Wallet = null;
        SetProperty(ref _wallets, tags, nameof(Wallets));
    }

    public void Clear()
    {
        Wallet = null;
        SetProperty(ref _wallets, Array.Empty<string>(), nameof(Wallets));
    }
}
