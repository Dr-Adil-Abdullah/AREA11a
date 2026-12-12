using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>Only the open history screen's disposable cache. Never a posting or export model.</summary>
public sealed class ProductHistoryLiveState
{
    private readonly Func<ServiceResult<ProductHistoryAccess>> _readAccess;
    private readonly Func<ServiceResult<ProductHistory>> _load;
    private bool _loaded;
    private bool _refreshing;

    public ProductHistoryLiveState(Func<ServiceResult<ProductHistoryAccess>> readAccess,
        Func<ServiceResult<ProductHistory>> load)
    {
        _readAccess = readAccess;
        _load = load;
    }

    public ObservableCollection<ProductPurchaseRow> Purchases { get; } = new();
    public ObservableCollection<ProductSaleRow> Sales { get; } = new();
    public bool ProfitVisible { get; private set; }
    public bool CostVisible { get; private set; }
    public string ProfitText { get; private set; } = "hidden";
    public string TotalsText { get; private set; } = string.Empty;
    public string Error { get; private set; } = string.Empty;
    public event Action? Changed;

    /// <summary>Scrub even detached row references before removing bindings. No stale totals on failure.</summary>
    public void Clear()
    {
        _loaded = false;
        ProfitVisible = CostVisible = false;
        ProfitText = "hidden";
        TotalsText = string.Empty;
        Error = string.Empty;
        foreach (var row in Purchases)
        {
            row.CostKnown = false;
            row.RatePaisa = row.LineTotalPaisa = 0;
        }
        foreach (var row in Sales)
        {
            row.ProfitPaisa = 0;
            row.ProfitKnown = false;
        }
        Purchases.Clear();
        Sales.Clear();
        Changed?.Invoke();
    }

    /// <summary>Lightweight fresh access check; reload rows only on first read or a changed gate.</summary>
    public void RefreshAccess()
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            var access = _readAccess();
            if (!access.Ok || access.Value is null)
            {
                Clear();
                Error = access.Error ?? "History access could not be verified. Sign in again.";
                Changed?.Invoke();
                return;
            }
            if (_loaded && ProfitVisible == access.Value.CanSeeProfit && CostVisible == access.Value.CanSeeCost)
                return;

            // Clear BEFORE a potentially failing read, not merely after a successful projection.
            Clear();
            var result = _load();
            if (!result.Ok || result.Value is null)
            {
                Error = result.Error ?? "The history could not be read.";
                Changed?.Invoke();
                return;
            }
            var history = result.Value;
            // Defence in depth: a screen cache never retains denied raw money.
            foreach (var row in history.Purchases)
            {
                row.CostKnown = history.CanSeeCost;
                if (!row.CostKnown) row.RatePaisa = row.LineTotalPaisa = 0;
            }
            foreach (var row in history.Sales)
            {
                row.ProfitKnown = history.CanSeeProfit;
                if (!row.ProfitKnown) row.ProfitPaisa = 0;
            }
            CostVisible = history.CanSeeCost;
            ProfitVisible = history.CanSeeProfit;
            TotalsText = "Bought " + history.BoughtQtyLabel + " (" + history.BoughtTotalLabel + ")"
                + "  ·  Sold before bill Extra Discount " + history.SoldQtyLabel + " (" + Money.Format(history.SoldPaisa) + ")";
            ProfitText = history.CanSeeProfit ? Money.Format(history.ProfitPaisa) : "hidden";
            foreach (var row in history.Purchases) Purchases.Add(row);
            foreach (var row in history.Sales) Sales.Add(row);
            _loaded = true;
            Changed?.Invoke();
        }
        catch (Exception)
        {
            Clear();
            Error = "History access could not be verified. Reopen history after checking your login and connection.";
            Changed?.Invoke();
        }
        finally { _refreshing = false; }
    }
}
