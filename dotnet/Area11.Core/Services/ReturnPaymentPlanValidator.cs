using System.Globalization;
using Area11.Core.Models;

namespace Area11.Core.Services;

/// <summary>
/// Pure C3 return-payment planning. It validates the four return parts (cash, online, Credit and
/// goods), fills only a missing Credit part, and never writes money or stock.
///
/// The planner intentionally does not know a customer's balance or credit limit. Those checks
/// belong to the transactional Return service that will eventually call it.
/// </summary>
public static class ReturnPaymentPlanValidator
{
    public static ReturnPaymentPlanResult Validate(
        PaymentPlan? plan,
        IReadOnlyCollection<string>? availableWalletIds = null,
        bool autoFillCredit = true)
    {
        if (plan is null)
        {
            return Failure(string.Empty, 0,
                "A return payment plan is required; nothing was saved.");
        }

        if (plan.TotalPaisa < 0)
        {
            return Failure(string.Empty, plan.TotalPaisa,
                "A return total cannot be negative.");
        }

        var route = NormalizePlanRoute(plan.Route);
        if (route is null)
        {
            var shown = string.IsNullOrWhiteSpace(plan.Route) ? "<blank>" : plan.Route.Trim();
            return Failure(string.Empty, plan.TotalPaisa,
                "Unknown return payment route '" + shown +
                "'. Choose cash, online, credit, goods, or split; no cash fallback is allowed.");
        }

        var wallets = NormalizeWalletCatalog(availableWalletIds);
        return route == PaymentRoutes.Split
            ? ValidateSplit(plan, wallets, autoFillCredit)
            : ValidateDirect(plan, route, wallets);
    }

    /// <summary>Write-side guard for the transactional return service; this method writes nothing.</summary>
    public static void RequireValid(
        PaymentPlan? plan,
        IReadOnlyCollection<string>? availableWalletIds = null,
        bool autoFillCredit = true)
    {
        var result = Validate(plan, availableWalletIds, autoFillCredit);
        if (!result.IsValid || !result.CanPost)
            throw new ValidationException(string.Join(Environment.NewLine, result.Errors));
    }

    private static ReturnPaymentPlanResult ValidateDirect(
        PaymentPlan plan,
        string route,
        HashSet<string>? wallets)
    {
        var errors = new List<string>();
        var supplied = plan.Parts ?? new List<PaymentPart>();
        if (supplied.Count != 0)
            errors.Add("A direct " + route + " return must not contain split parts; choose split instead.");

        if (route == ReturnPaymentRoutes.Goods)
        {
            errors.Add("Goods exchange must be a part of a split return, not a separate payment method.");
            return Failure(route, plan.TotalPaisa, errors.ToArray());
        }

        if (route == "advance")
        {
            errors.Add("Advance is calculated from excess money; it is not a separate return payment part.");
            return Failure(route, plan.TotalPaisa, errors.ToArray());
        }

        if (route is not (PaymentRoutes.Cash or PaymentRoutes.Online or PaymentRoutes.Credit))
        {
            errors.Add("Unknown direct return route '" + route + "'.");
            return Failure(route, plan.TotalPaisa, errors.ToArray());
        }

        if (plan.TotalPaisa <= 0)
            errors.Add("A direct return payment must be greater than zero paisa.");

        var wallet = CleanWallet(plan.WalletId);
        if (route == PaymentRoutes.Online)
            ValidateWallet(wallet, "Direct online return", wallets, errors);
        else if (wallet is not null)
            errors.Add("Wallet id is allowed only on an online return, not on " + route + ".");

        if (errors.Count != 0)
            return Failure(route, plan.TotalPaisa, errors.ToArray());

        var part = new PaymentPart
        {
            Route = route,
            AmountPaisa = plan.TotalPaisa,
            WalletId = route == PaymentRoutes.Online ? wallet : null
        };
        return Build(plan, route, new List<PaymentPart> { part }, errors,
            plan.TotalPaisa, route == PaymentRoutes.Online ? wallet : null);
    }

    private static ReturnPaymentPlanResult ValidateSplit(
        PaymentPlan plan,
        HashSet<string>? wallets,
        bool autoFillCredit)
    {
        var errors = new List<string>();
        var parts = new List<PaymentPart>();
        var supplied = plan.Parts ?? new List<PaymentPart>();
        var partsTotal = 0L;
        var hasCredit = false;
        var hasAdvance = false;
        var onlineWallets = new List<string>();

        if (!string.IsNullOrWhiteSpace(plan.WalletId))
            errors.Add("A split return must put the wallet on its online part, not on the plan.");

        if (supplied.Count == 0)
        {
            if (plan.TotalPaisa == 0)
                return Build(plan, PaymentRoutes.Split, parts, errors, 0, null);
            if (!autoFillCredit)
            {
                errors.Add("Split return requires explicit payment parts; no remainder is assumed.");
                return Failure(PaymentRoutes.Split, plan.TotalPaisa, errors.ToArray());
            }

            // A full-credit return is the one case where Credit may be filled with no other part.
            parts.Add(new PaymentPart
            {
                Route = PaymentRoutes.Credit,
                AmountPaisa = plan.TotalPaisa
            });
            hasCredit = true;
            partsTotal = plan.TotalPaisa;
        }
        else
        {
            for (var index = 0; index < supplied.Count; index++)
            {
                var part = supplied[index];
                if (part is null)
                {
                    errors.Add("Split return part " + (index + 1) + " is missing.");
                    continue;
                }

                if (IsAdvance(part.Route))
                {
                    hasAdvance = true;
                    continue;
                }

                var partRoute = ReturnPaymentRoutes.NormalizePart(part.Route);
                if (partRoute is null || partRoute == PaymentRoutes.Split)
                {
                    errors.Add("Split return part " + (index + 1) +
                        " has an invalid route. Use cash, online, credit, or goods; split cannot be nested.");
                    continue;
                }

                if (partRoute == PaymentRoutes.Credit) hasCredit = true;
                if (part.AmountPaisa <= 0)
                {
                    errors.Add("Split return part " + (index + 1) +
                        " must have a positive amount in paisa.");
                    continue;
                }

                try
                {
                    partsTotal = checked(partsTotal + part.AmountPaisa);
                }
                catch (OverflowException)
                {
                    errors.Add("The split return parts total is too large for the supported paisa range.");
                    return Failure(PaymentRoutes.Split, plan.TotalPaisa, errors.ToArray());
                }

                var wallet = CleanWallet(part.WalletId);
                if (partRoute == PaymentRoutes.Online)
                {
                    ValidateWallet(wallet, "Split return part " + (index + 1) + " online payment",
                        wallets, errors);
                    if (wallet is not null) onlineWallets.Add(wallet);
                }
                else if (wallet is not null)
                {
                    errors.Add("Split return part " + (index + 1) +
                        " has a wallet id, but wallet id is allowed only on an online part.");
                }

                parts.Add(new PaymentPart
                {
                    Route = partRoute,
                    AmountPaisa = part.AmountPaisa,
                    WalletId = partRoute == PaymentRoutes.Online ? wallet : null,
                    TransactionRef = string.IsNullOrWhiteSpace(part.TransactionRef)
                        ? null : part.TransactionRef.Trim()
                });
            }
        }

        if (hasAdvance)
        {
            errors.Add(hasCredit
                ? "Credit and Advance cannot be used together in one return. Reduce one part; Advance is calculated from excess money, not entered as a split part."
                : "Advance is calculated from excess money; it is not a separate return split part.");
        }

        if (!hasCredit && autoFillCredit && supplied.Count != 0)
        {
            var remainder = plan.TotalPaisa - partsTotal;
            if (remainder > 0)
            {
                // Q1: only Credit is filled automatically. Cash, Online and goods stay manual.
                parts.Add(new PaymentPart
                {
                    Route = PaymentRoutes.Credit,
                    AmountPaisa = remainder
                });
                partsTotal = plan.TotalPaisa;
                hasCredit = true;
            }
            else if (remainder < 0)
            {
                errors.Add("Split return exceeds the return total by " + FormatPaisa(-remainder) +
                    "; reduce a part. No cash or Advance remainder is invented.");
            }
        }
        else if (supplied.Count != 0)
        {
            var remaining = plan.TotalPaisa - partsTotal;
            if (remaining > 0)
                errors.Add("Split return is short by " + FormatPaisa(remaining) +
                    "; add or increase Credit explicitly. An entered Credit part is never silently rewritten.");
            else if (remaining < 0)
                errors.Add("Split return exceeds the return total by " + FormatPaisa(-remaining) +
                    "; reduce a part.");
        }

        var distinctWallets = onlineWallets
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (distinctWallets.Count > 1)
            errors.Add("Use only one Wallet per return split; put additional details in Note.");

        var resultWallet = distinctWallets.Count == 1 ? distinctWallets[0] : null;
        return Build(plan, PaymentRoutes.Split, parts, errors, partsTotal, resultWallet);
    }

    private static ReturnPaymentPlanResult Build(
        PaymentPlan plan,
        string route,
        List<PaymentPart> parts,
        List<string> errors,
        long partsTotal,
        string? walletId)
    {
        var cash = 0L;
        var online = 0L;
        var credit = 0L;
        var goods = 0L;
        foreach (var part in parts)
        {
            switch (part.Route)
            {
                case PaymentRoutes.Cash:
                    cash = checked(cash + part.AmountPaisa);
                    break;
                case PaymentRoutes.Online:
                    online = checked(online + part.AmountPaisa);
                    break;
                case PaymentRoutes.Credit:
                    credit = checked(credit + part.AmountPaisa);
                    break;
                case ReturnPaymentRoutes.Goods:
                    goods = checked(goods + part.AmountPaisa);
                    break;
            }
        }

        var remaining = plan.TotalPaisa - partsTotal;
        return new ReturnPaymentPlanResult
        {
            IsValid = errors.Count == 0,
            Route = route,
            TotalPaisa = plan.TotalPaisa,
            PartsTotalPaisa = partsTotal,
            RemainingPaisa = remaining,
            CashPaisa = cash,
            OnlinePaisa = online,
            CreditPaisa = credit,
            GoodsPaisa = goods,
            WalletId = walletId,
            Parts = parts.AsReadOnly(),
            Errors = errors.ToArray()
        };
    }

    private static ReturnPaymentPlanResult Failure(string route, long totalPaisa, params string[] errors) =>
        new()
        {
            IsValid = false,
            Route = route,
            TotalPaisa = totalPaisa,
            RemainingPaisa = totalPaisa,
            Errors = errors
        };

    private static string? NormalizePlanRoute(string? route)
    {
        if (string.IsNullOrWhiteSpace(route)) return null;
        var clean = route.Trim().ToLowerInvariant();
        return clean switch
        {
            PaymentRoutes.Cash => PaymentRoutes.Cash,
            PaymentRoutes.Online => PaymentRoutes.Online,
            PaymentRoutes.Credit => PaymentRoutes.Credit,
            PaymentRoutes.Split => PaymentRoutes.Split,
            ReturnPaymentRoutes.Goods or "product" => ReturnPaymentRoutes.Goods,
            "advance" => "advance",
            _ => null
        };
    }

    private static bool IsAdvance(string? route) =>
        string.Equals(route?.Trim(), "advance", StringComparison.OrdinalIgnoreCase);

    private static void ValidateWallet(
        string? wallet,
        string label,
        HashSet<string>? availableWallets,
        List<string> errors)
    {
        if (wallet is null)
        {
            errors.Add(label + " requires an explicitly selected wallet; no default wallet is allowed.");
            return;
        }

        if (availableWallets is not null && !availableWallets.Contains(wallet))
            errors.Add(label + " wallet '" + wallet + "' is not in the supplied active wallet list.");
    }

    private static HashSet<string>? NormalizeWalletCatalog(IReadOnlyCollection<string>? walletIds)
    {
        if (walletIds is null) return null;
        return new HashSet<string>(
            walletIds.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id!.Trim()),
            StringComparer.OrdinalIgnoreCase);
    }

    private static string? CleanWallet(string? walletId) =>
        string.IsNullOrWhiteSpace(walletId) ? null : walletId.Trim();

    private static string FormatPaisa(long amount) =>
        amount.ToString(CultureInfo.InvariantCulture) + " paisa";
}
