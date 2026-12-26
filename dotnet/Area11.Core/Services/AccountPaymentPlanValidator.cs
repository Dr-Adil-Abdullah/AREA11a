using Area11.Core.Models;

namespace Area11.Core.Services;

/// <summary>
/// Pure planner for the owner's standalone account-screen rule. The plan total is the amount being
/// reconciled. Cash and Online are real money and lower the signed balance; Credit only describes
/// the unpaid remainder and cannot create a new supplier payable or customer khata by itself.
///
/// A split must contain some Cash or Online. If those parts exceed the current balance, Credit is
/// zero and the caller applies its existing Advance policy to the excess. No route is inferred as
/// cash, and no Goods or Advance part is accepted here.
/// </summary>
public static class AccountPaymentPlanValidator
{
    public static AccountPaymentPlanResult Validate(
        PaymentPlan? plan,
        long balancePaisa,
        IReadOnlyCollection<string>? availableWalletIds = null)
    {
        if (plan is null)
            return Failure(0, "An account payment plan is required; nothing was saved.");

        var route = PaymentRoutes.Normalize(plan.Route);
        if (route != PaymentRoutes.Split)
        {
            var shown = string.IsNullOrWhiteSpace(plan.Route) ? "<blank>" : plan.Route.Trim();
            return Failure(plan.TotalPaisa,
                "Unknown account split route '" + shown + "'. Choose split; no cash fallback is allowed.");
        }

        var errors = new List<string>();
        if (plan.TotalPaisa <= 0)
            errors.Add("The account amount being reconciled must be greater than zero paisa.");
        if (!string.IsNullOrWhiteSpace(plan.WalletId))
            errors.Add("A split account plan must put the wallet on its Online part, not on the plan.");

        var supplied = plan.Parts ?? new List<PaymentPart>();
        var parts = new List<PaymentPart>();
        var wallets = NormalizeWalletCatalog(availableWalletIds);
        var onlineWallets = new List<string>();
        long cash = 0;
        long online = 0;
        long enteredCredit = 0;
        long partsTotal = 0;
        var overflow = false;

        foreach (var part in supplied)
        {
            if (part is null)
            {
                errors.Add("An account split part is missing.");
                continue;
            }

            var partRoute = PaymentRoutes.Normalize(part.Route);
            if (partRoute is null || partRoute == PaymentRoutes.Split)
            {
                errors.Add("Account split parts may only be Cash, Online, or the calculated Credit remainder; " +
                    "Goods, Advance, and nested Split are not account payment parts.");
                continue;
            }
            if (part.AmountPaisa <= 0)
            {
                errors.Add("Every account split part must have a positive amount in paisa.");
                continue;
            }

            try
            {
                partsTotal = checked(partsTotal + part.AmountPaisa);
                switch (partRoute)
                {
                    case PaymentRoutes.Cash:
                        cash = checked(cash + part.AmountPaisa);
                        break;
                    case PaymentRoutes.Online:
                        online = checked(online + part.AmountPaisa);
                        break;
                    case PaymentRoutes.Credit:
                        enteredCredit = checked(enteredCredit + part.AmountPaisa);
                        break;
                }
            }
            catch (OverflowException)
            {
                overflow = true;
                errors.Add("The account split parts are too large for the supported paisa range.");
                break;
            }

            var wallet = CleanWallet(part.WalletId);
            if (partRoute == PaymentRoutes.Online)
            {
                ValidateWallet(wallet, "Account split Online part", wallets, errors);
                if (wallet is not null) onlineWallets.Add(wallet);
            }
            else if (wallet is not null)
            {
                errors.Add("A wallet is allowed only on an Online account split part, not on " + partRoute + ".");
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

        if (overflow || errors.Count != 0)
            return Build(plan, cash, online, enteredCredit, partsTotal, parts, errors);

        long paid;
        try
        {
            paid = checked(cash + online);
        }
        catch (OverflowException)
        {
            return Build(plan, cash, online, enteredCredit, partsTotal, parts,
                new List<string> { "The Cash and Online account parts are too large for the supported paisa range." });
        }

        if (paid <= 0)
            errors.Add("A standalone account split needs Cash or Online; a Credit-only settlement is not a payment or receipt.");

        long credit = 0;
        var balanceTotalAdvance = false;
        if (paid > balancePaisa)
        {
            // The existing balance can be the amount being reconciled. In that form the actual
            // money parts may exceed it; Credit stays zero and the caller applies Advance to the
            // excess. The other Advance form requires the money parts to equal the entered total.
            balanceTotalAdvance = balancePaisa > 0 && plan.TotalPaisa == balancePaisa;
            if (enteredCredit != 0)
                errors.Add("Credit must be zero when Cash and Online exceed the current balance; use the Advance rule for the excess.");
            if (!balanceTotalAdvance && paid != plan.TotalPaisa)
            {
                if (paid > plan.TotalPaisa)
                    errors.Add("Cash and Online exceed the account split total; reduce a part. Credit cannot be negative.");
                else
                    errors.Add("Cash and Online exceed the balance but do not cover the split total; reduce the total or add enough Cash/Online.");
            }
        }
        else if (paid > plan.TotalPaisa)
        {
            errors.Add("Cash and Online exceed the account split total; reduce a part. Credit cannot be negative.");
        }
        else
        {
            credit = plan.TotalPaisa - paid;
            var remainingBalance = balancePaisa - paid;
            if (credit > remainingBalance)
                errors.Add("The split total is above the current balance; reduce it, or use enough Cash/Online for the existing Advance rule.");
            if (enteredCredit > 0 && enteredCredit != credit)
                errors.Add("Credit must equal the remaining amount of this account split; an entered Credit part is never silently rewritten.");
            if (enteredCredit == 0 && credit > 0)
            {
                parts.Add(new PaymentPart { Route = PaymentRoutes.Credit, AmountPaisa = credit });
                partsTotal = checked(partsTotal + credit);
            }
        }

        var distinctWallets = onlineWallets.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distinctWallets.Count > 1)
            errors.Add("Use only one Wallet per account split; put additional details in Note.");

        if (errors.Count == 0)
        {
            // On the normal path the calculated Credit makes the parts equal the plan total. On
            // the exact Advance path paid already equals the total and Credit is zero. The
            // balance-total Advance form is the explicit exception: its excess is Advance, not
            // an unallocated remainder. Keep the guard for every other path.
            try
            {
                partsTotal = checked(paid + credit);
                if (!balanceTotalAdvance && partsTotal != plan.TotalPaisa)
                    errors.Add("The account split parts must equal the amount being reconciled; reduce a part.");
            }
            catch (OverflowException)
            {
                errors.Add("The account split parts are too large for the supported paisa range.");
            }
        }
        var remaining = errors.Count == 0 ? 0 : SafeRemaining(plan.TotalPaisa, partsTotal);
        return Build(plan, cash, online, credit, partsTotal, parts, errors, paid, remaining);
    }

    private static AccountPaymentPlanResult Build(
        PaymentPlan plan,
        long cash,
        long online,
        long credit,
        long partsTotal,
        List<PaymentPart> parts,
        List<string> errors,
        long? paid = null,
        long? remaining = null)
    {
        var actualPaid = paid ?? SafeSum(cash, online);
        return new AccountPaymentPlanResult
        {
            IsValid = errors.Count == 0,
            Route = PaymentRoutes.Split,
            TotalPaisa = plan.TotalPaisa,
            CashPaisa = cash,
            OnlinePaisa = online,
            CreditPaisa = credit,
            PaidPaisa = actualPaid,
            PartsTotalPaisa = partsTotal,
            RemainingPaisa = remaining ?? SafeRemaining(plan.TotalPaisa, partsTotal),
            Parts = parts.AsReadOnly(),
            Errors = errors.ToArray()
        };
    }

    private static long SafeRemaining(long total, long partsTotal)
    {
        try { return Math.Max(0, checked(total - partsTotal)); }
        catch (OverflowException) { return total > 0 ? long.MaxValue : 0; }
    }

    private static AccountPaymentPlanResult Failure(long total, params string[] errors) => new()
    {
        IsValid = false,
        Route = PaymentRoutes.Split,
        TotalPaisa = total,
        RemainingPaisa = total,
        Errors = errors.ToArray()
    };

    private static long SafeSum(long first, long second)
    {
        try { return checked(first + second); }
        catch (OverflowException) { return long.MaxValue; }
    }

    private static string? CleanWallet(string? walletId) =>
        string.IsNullOrWhiteSpace(walletId) ? null : walletId.Trim();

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

    private static HashSet<string>? NormalizeWalletCatalog(IReadOnlyCollection<string>? walletIds) =>
        walletIds is null ? null : new HashSet<string>(
            walletIds.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id!.Trim()),
            StringComparer.OrdinalIgnoreCase);
}
