using System.Globalization;
using Area11.Core.Models;

namespace Area11.Core.Services;

/// <summary>
/// Pure, shared payment-plan validation. It never opens a database, selects a wallet, fills a
/// missing part, or converts an unknown route to cash. Callers can optionally supply the active
/// wallet ids when they want existence checking as well as the mandatory non-blank selection.
/// </summary>
public static class PaymentPlanValidator
{
    public static PaymentPlanValidationResult Validate(
        PaymentPlan? plan,
        IReadOnlyCollection<string>? availableWalletIds = null,
        bool allowIncomplete = false,
        PaymentPlanOptions? options = null)
    {
        if (plan is null)
        {
            return Failure(null, plan?.TotalPaisa ?? 0,
                "A payment plan is required; nothing was saved.");
        }

        var errors = new List<string>();
        var route = PaymentRoutes.Normalize(plan.Route);
        if (route is null)
        {
            var shown = string.IsNullOrWhiteSpace(plan.Route) ? "<blank>" : plan.Route.Trim();
            errors.Add("Unknown payment route '" + shown +
                "'. Choose cash, online, credit, or split; no cash fallback is allowed.");
            return Failure(route, plan.TotalPaisa, errors.ToArray());
        }

        if (plan.TotalPaisa <= 0)
            errors.Add("The bill total must be greater than zero paisa.");

        options ??= new PaymentPlanOptions();
        var suppliedParts = plan.Parts ?? new List<PaymentPart>();
        var normalizedParts = new List<PaymentPart>();
        var wallets = NormalizeWalletCatalog(availableWalletIds);
        var partsTotal = 0L;
        var overflow = false;

        if (route == PaymentRoutes.Split)
        {
            ValidateSplit(plan, suppliedParts, wallets, errors, normalizedParts,
                ref partsTotal, ref overflow, allowIncomplete, options);
        }
        else
        {
            ValidateDirect(plan, suppliedParts, route, wallets, errors, normalizedParts,
                ref partsTotal);
        }

        var remaining = overflow || plan.TotalPaisa <= 0
            ? plan.TotalPaisa
            : plan.TotalPaisa - partsTotal;
        return new PaymentPlanValidationResult
        {
            IsValid = errors.Count == 0,
            Route = route,
            PartsTotalPaisa = partsTotal,
            RemainingPaisa = remaining,
            Parts = normalizedParts.AsReadOnly(),
            Errors = errors.ToArray()
        };
    }

    /// <summary>Write-side guard for a later caller; this method itself still writes nothing.</summary>
    public static void RequireValid(PaymentPlan? plan,
        IReadOnlyCollection<string>? availableWalletIds = null,
        PaymentPlanOptions? options = null)
    {
        var result = Validate(plan, availableWalletIds, options: options);
        if (!result.IsValid)
            throw new ValidationException(string.Join(Environment.NewLine, result.Errors));
    }

    private static void ValidateDirect(
        PaymentPlan plan,
        IReadOnlyList<PaymentPart> suppliedParts,
        string route,
        HashSet<string>? wallets,
        List<string> errors,
        List<PaymentPart> normalizedParts,
        ref long partsTotal)
    {
        if (suppliedParts.Count != 0)
            errors.Add("A direct " + route + " route must not contain split parts; use the split route instead.");

        if (route == PaymentRoutes.Online)
        {
            ValidateWallet(plan.WalletId, "Direct online payment", wallets, errors);
        }
        else if (!string.IsNullOrWhiteSpace(plan.WalletId))
        {
            errors.Add("Wallet id is allowed only on an online payment, not on " + route + ".");
        }

        if (plan.TotalPaisa <= 0) return;

        partsTotal = plan.TotalPaisa;
        normalizedParts.Add(new PaymentPart
        {
            Route = route,
            AmountPaisa = plan.TotalPaisa,
            WalletId = route == PaymentRoutes.Online ? CleanWallet(plan.WalletId) : null
        });
    }

    private static void ValidateSplit(
        PaymentPlan plan,
        IReadOnlyList<PaymentPart> suppliedParts,
        HashSet<string>? wallets,
        List<string> errors,
        List<PaymentPart> normalizedParts,
        ref long partsTotal,
        ref bool overflow,
        bool allowIncomplete,
        PaymentPlanOptions options)
    {
        var hasCredit = false;
        var onlineWallets = new List<string>();
        if (!string.IsNullOrWhiteSpace(plan.WalletId))
            errors.Add("A split plan must put each wallet id on its online part, not on the plan.");

        if (suppliedParts.Count == 0 && options.AutoFillCredit && plan.TotalPaisa > 0)
        {
            // C3 account screens opt into this rule explicitly. A wholly Credit payment is still
            // checked against the party's limit by the transactional service.
            normalizedParts.Add(new PaymentPart { Route = PaymentRoutes.Credit, AmountPaisa = plan.TotalPaisa });
            hasCredit = true;
            partsTotal = plan.TotalPaisa;
        }
        else if (suppliedParts.Count == 0 && !allowIncomplete)
        {
            errors.Add("Split payment requires explicit payment parts; no cash remainder is assumed.");
        }

        for (var index = 0; index < suppliedParts.Count; index++)
        {
            var part = suppliedParts[index];
            if (part is null)
            {
                errors.Add("Split part " + (index + 1) + " is missing.");
                continue;
            }

            var partRoute = ReturnPaymentRoutes.NormalizePart(part.Route);
            if (partRoute is null || partRoute == PaymentRoutes.Split
                || (partRoute == ReturnPaymentRoutes.Goods && !options.AllowGoods))
            {
                errors.Add("Split part " + (index + 1) +
                    " has an invalid route. Use cash, online, or credit"
                    + (options.AllowGoods ? ", or goods" : string.Empty)
                    + "; split cannot be nested.");
            }
            else
            {
                if (partRoute == PaymentRoutes.Credit) hasCredit = true;
                normalizedParts.Add(new PaymentPart
                {
                    Route = partRoute,
                    AmountPaisa = part.AmountPaisa,
                    WalletId = CleanWallet(part.WalletId),
                    TransactionRef = string.IsNullOrWhiteSpace(part.TransactionRef)
                        ? null : part.TransactionRef.Trim()
                });
            }

            if (part.AmountPaisa <= 0)
            {
                errors.Add("Split part " + (index + 1) + " must have a positive amount in paisa.");
            }
            else
            {
                try
                {
                    partsTotal = checked(partsTotal + part.AmountPaisa);
                }
                catch (OverflowException)
                {
                    overflow = true;
                    errors.Add("The split parts total is too large for the supported paisa range.");
                }
            }

            if (partRoute == PaymentRoutes.Online)
            {
                ValidateWallet(part.WalletId, "Split part " + (index + 1) + " online payment",
                    wallets, errors);
                var wallet = CleanWallet(part.WalletId);
                if (wallet is not null) onlineWallets.Add(wallet);
            }
            else if (partRoute != PaymentRoutes.Online && !string.IsNullOrWhiteSpace(part.WalletId))
            {
                errors.Add("Split part " + (index + 1) +
                    " has a wallet id, but wallet id is allowed only on an online part.");
            }
        }

        if (overflow || plan.TotalPaisa <= 0) return;

        var remaining = plan.TotalPaisa - partsTotal;
        if (options.AutoFillCredit && !hasCredit && remaining > 0)
        {
            // Only Credit is filled. In particular, an explicitly entered Credit part is not
            // rewritten, and a shortfall can never silently become cash or Advance.
            normalizedParts.Add(new PaymentPart { Route = PaymentRoutes.Credit, AmountPaisa = remaining });
            partsTotal = checked(partsTotal + remaining);
            remaining = 0;
        }

        if (remaining > 0 && !allowIncomplete)
        {
            errors.Add("Split parts are short by " + FormatPaisa(remaining) +
                (options.AutoFillCredit
                    ? "; increase or add Credit explicitly. An entered Credit part is never silently rewritten."
                    : "; add an explicit part. The remainder is not assigned to cash."));
        }
        else if (remaining < 0)
        {
            errors.Add("Split parts exceed the bill by " + FormatPaisa(-remaining) +
                "; the payment parts are more than the bill.");
        }

        if (options.SingleWallet)
        {
            var distinctWallets = onlineWallets.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (distinctWallets.Count > 1)
                errors.Add("Use only one Wallet per split; put additional details in Note.");
        }
    }

    private static void ValidateWallet(
        string? walletId,
        string label,
        HashSet<string>? availableWallets,
        List<string> errors)
    {
        var clean = CleanWallet(walletId);
        if (clean is null)
        {
            errors.Add(label + " requires an explicitly selected wallet; no default wallet is allowed.");
            return;
        }

        if (availableWallets is not null && !availableWallets.Contains(clean))
            errors.Add(label + " wallet '" + clean + "' is not in the supplied active wallet list.");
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

    private static PaymentPlanValidationResult Failure(string? route, long totalPaisa,
        params string[] errors) =>
        new()
        {
            IsValid = false,
            Route = route,
            PartsTotalPaisa = 0,
            RemainingPaisa = totalPaisa,
            Errors = errors
        };
}
