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

    private static void Require(SettingsService settings, string partyKey, string partyLabel, long advancePaisa)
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
        if (advancePaisa > capPaisa)
        {
            throw new ValidationException(
                partyLabel + " advance of " + Money.Format(advancePaisa) + " exceeds the per-transaction cap of "
                + Money.Format(capPaisa) + ". Nothing was saved.");
        }
    }
}
