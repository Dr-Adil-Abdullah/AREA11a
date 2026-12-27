using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>One immutable item detail captured from the committed purchase result.</summary>
public sealed class PurchaseSuccessItem
{
    public int ProductId { get; init; }

    public string ProductName { get; init; } = string.Empty;
    public string QuantityText { get; init; } = string.Empty;
    public string BatchNo { get; init; } = string.Empty;
    public string Expiry { get; init; } = string.Empty;
    public bool IsSample { get; init; }

    public string BatchText => string.IsNullOrWhiteSpace(BatchNo) ? "Batch not recorded" : "Batch " + BatchNo;
    public string ExpiryText => string.IsNullOrWhiteSpace(Expiry) ? "Expiry not recorded" : "Expiry " + Expiry;
    public string LineKind => IsSample ? "Free / bonus line" : "Purchased line";
}

/// <summary>A read-only snapshot of the committed purchase, not the next delivery's changing form.</summary>
public sealed class PurchaseSuccessViewModel
{
    private readonly PurchaseResult _purchase;

    public PurchaseSuccessViewModel(AppServices services, PurchaseResult purchase, string printStatus)
    {
        _purchase = purchase ?? throw new ArgumentNullException(nameof(purchase));
        var appName = services.Settings.GetString("brand.appName").Trim();
        WindowTitle = (appName.Length == 0 ? BuildInfo.WindowTitle : appName) + " — Purchase completed";
        Invoice = purchase.Code;
        Supplier = string.IsNullOrWhiteSpace(purchase.SupplierName) ? "Supplier" : purchase.SupplierName;
        Items = (purchase.Lines ?? new List<PurchaseResultLine>()).Select(line => new PurchaseSuccessItem
        {
            ProductId = line.ProductId,
            ProductName = line.ProductName,
            QuantityText = Qty.Format(line.Quantity) + " " + Packs.Display(line.Unit),
            BatchNo = line.BatchNo ?? string.Empty,
            Expiry = line.ExpiryDate ?? string.Empty,
            IsSample = line.IsSample
        }).ToList();
        var productIds = new HashSet<int>();
        var identifiedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Items.Where(item => item.ProductId > 0))
        {
            productIds.Add(item.ProductId);
            if (!string.IsNullOrWhiteSpace(item.ProductName))
                identifiedNames.Add(item.ProductName.Trim());
        }

        // Older committed results have no ProductId. Use their names only when no identified
        // line already represents the same product; otherwise a mixed old/new receipt counts it
        // twice. Different IDs with the same name still remain distinct products.
        var legacyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Items.Where(item => item.ProductId <= 0
                     && !string.IsNullOrWhiteSpace(item.ProductName)
                     && !identifiedNames.Contains(item.ProductName.Trim())))
        {
            legacyNames.Add(item.ProductName.Trim());
        }
        ItemLines = (productIds.Count + legacyNames.Count).ToString(CultureInfo.InvariantCulture);
        PaymentText = BuildPaymentText(purchase);
        TotalText = MoneyLabel(purchase.TotalPaisa);
        PaidText = MoneyLabel(purchase.PaidPaisa);
        CreditText = MoneyLabel(purchase.DuePaisa);
        // Show the resulting supplier advance when one remains; otherwise show the excess that
        // was applied to an older payable. The window binds only one of these balance panels.
        AdvanceText = MoneyLabel(purchase.SupplierAdvancePaisa > 0
            ? purchase.SupplierAdvancePaisa
            : purchase.AdvancePaisa);
        SupplierAdvanceText = MoneyLabel(purchase.SupplierAdvancePaisa);
        PrintStatus = printStatus;
    }

    public string WindowTitle { get; }
    public string Invoice { get; }
    public string Supplier { get; }
    public IReadOnlyList<PurchaseSuccessItem> Items { get; }
    public string ItemLines { get; }
    public string PaymentText { get; }
    public string TotalText { get; }
    public string PaidText { get; }
    public string CreditText { get; }
    public string AdvanceText { get; }
    public string SupplierAdvanceText { get; }
    public bool ShowDue => _purchase.DuePaisa > 0;
    public bool ShowAdvance => !ShowDue
        && (_purchase.AdvancePaisa > 0 || _purchase.SupplierAdvancePaisa > 0);
    public bool ShowBalance => ShowDue || ShowAdvance;
    public string AdvanceLabel => _purchase.SupplierAdvancePaisa > 0
        ? "Supplier advance after saving"
        : "Paid above this bill";
    public string PrintStatus { get; }

    private string MoneyLabel(long amountPaisa) =>
        _purchase.CostKnown ? Money.Format(amountPaisa) : "hidden";

    private static string BuildPaymentText(PurchaseResult purchase)
    {
        if (purchase.PaymentParts is { Count: > 0 })
        {
            return string.Join(" · ", purchase.PaymentParts.Select(part =>
                RouteLabel(part.Route) + " " + (purchase.CostKnown ? Money.Format(part.AmountPaisa) : "hidden")));
        }
        return string.IsNullOrWhiteSpace(purchase.PaymentMethod)
            ? "Payment route not recorded"
            : RouteLabel(purchase.PaymentMethod);
    }

    private static string RouteLabel(string? route) => route?.Trim().ToLowerInvariant() switch
    {
        "cash" => "Cash",
        "online" => "Online",
        "credit" => "Credit",
        "split" => "Split",
        _ => "Not recorded"
    };
}
