using System.Globalization;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>Fail-closed settings and per-transaction cap for newly created account advances.</summary>
internal static class AdvancePolicy
{
    private const decimal MaximumCapRupees = 1_000_000_000_000m;

    public static void RequireCustomerAdvance(SettingsService settings, long advancePaisa) =>
        Require(settings, "customer", "Customer", advancePaisa);

    public static void RequireSupplierAdvance(SettingsService settings, long advancePaisa) =>
        Require(settings, "supplier", "Supplier", advancePaisa);

    /// <summary>
    /// Purchase overpayments use the supplier's remaining advance allowance. The existing
    /// standalone account payments keep their per-transaction rule; this method is deliberately
    /// Purchase-specific so the two account flows do not silently change one another.
    /// </summary>
    public static void RequireSupplierPurchaseAdvance(
        SettingsService settings, long advancePaisa, long currentAdvancePaisa) =>
        Require(settings, "supplier", "Supplier", advancePaisa, currentAdvancePaisa, remainingLimit: true);

    private static void Require(
        SettingsService settings,
        string partyKey,
        string partyLabel,
        long advancePaisa,
        long currentAdvancePaisa = 0,
        bool remainingLimit = false)
    {
        if (advancePaisa <= 0) return;

        var enabledKey = "advance." + partyKey + ".enabled";
        var enabledRaw = settings.GetRaw(enabledKey).Trim();
        var enabled = enabledRaw switch
        {
            "true" or "1" => true,
            "false" or "0" => false,
            _ => throw new ValidationException(
                "The " + partyLabel.ToLowerInvariant() + " advance setting is invalid. Review Settings; nothing was saved.")
        };

        if (!enabled)
            throw new ValidationException(
                partyLabel + " advances are disabled. Collect or pay no more than the amount currently owed.");

        var capKey = "advance." + partyKey + ".maxRupees";
        if (!decimal.TryParse(settings.GetRaw(capKey), NumberStyles.Float, CultureInfo.InvariantCulture, out var capRupees)
            || capRupees is < 0 or > MaximumCapRupees
            || capRupees != decimal.Round(capRupees, 2, MidpointRounding.AwayFromZero))
        {
            throw new ValidationException(
                "The " + partyLabel.ToLowerInvariant() + " advance cap is invalid. Review Settings; nothing was saved.");
        }

        var capPaisa = Money.ToPaisa(capRupees);
        var currentAdvance = Math.Max(0, currentAdvancePaisa);
        var allowedPaisa = remainingLimit && currentAdvance >= capPaisa
            ? 0
            : remainingLimit ? capPaisa - currentAdvance : capPaisa;
        if (advancePaisa > allowedPaisa)
        {
            if (remainingLimit)
            {
                throw new ValidationException(
                    partyLabel + " advance of " + Money.Format(advancePaisa)
                    + " exceeds the remaining supplier advance limit of " + Money.Format(allowedPaisa)
                    + ". Current supplier advance: " + Money.Format(currentAdvance)
                    + ". Nothing was saved.");
            }
            throw new ValidationException(
                partyLabel + " advance of " + Money.Format(advancePaisa) + " exceeds the per-transaction cap of "
                + Money.Format(capPaisa) + ". Nothing was saved.");
        }
    }
}
