namespace Area11.Core.Models;

/// <summary>
/// Stable payment-route identifiers used at the Core boundary. These are deliberately strings,
/// like the existing saved payment rows, so C1 does not require a schema or serialization migration.
/// </summary>
public static class PaymentRoutes
{
    public const string Cash = "cash";
    public const string Online = "online";
    public const string Credit = "credit";
    public const string Split = "split";

    public static readonly IReadOnlyList<string> All = Array.AsReadOnly(
        new[] { Cash, Online, Credit, Split });

    /// <summary>Returns the canonical lower-case route, or null for an unknown/blank value.</summary>
    public static string? Normalize(string? route)
    {
        if (string.IsNullOrWhiteSpace(route)) return null;
        var clean = route.Trim().ToLowerInvariant();
        return clean is Cash or Online or Credit or Split ? clean : null;
    }

    /// <summary>Split is a plan, never a nested payment-part route.</summary>
    public static bool IsPartRoute(string? route)
    {
        var clean = Normalize(route);
        return clean is Cash or Online or Credit;
    }
}

/// <summary>One explicit part of a split payment plan.</summary>
public sealed class PaymentPart
{
    /// <summary>cash | online | credit. Split is not allowed inside a part.</summary>
    public string Route { get; set; } = string.Empty;

    public long AmountPaisa { get; set; }

    /// <summary>Required for online; must be empty for cash and credit.</summary>
    public string? WalletId { get; set; }

    /// <summary>Optional wallet transaction reference; it does not replace WalletId.</summary>
    public string? TransactionRef { get; set; }
}

/// <summary>
/// A route and its logical payment parts. Route describes settlement; it does not describe the
/// business purpose of the document. Purpose is reserved for the later C4 purpose layer and is not
/// validated or persisted by C1.
///
/// For a direct cash/online/credit route, Parts is empty and WalletId is used only by direct online.
/// For split, Parts is mandatory and WalletId belongs on each online part, never on the plan.
/// </summary>
public sealed class PaymentPlan
{
    public string Route { get; set; } = string.Empty;

    public long TotalPaisa { get; set; }

    /// <summary>Direct online wallet selection. There is no default wallet fallback.</summary>
    public string? WalletId { get; set; }

    public List<PaymentPart> Parts { get; set; } = new();

    /// <summary>Reserved for C4; intentionally not a C1 validation rule.</summary>
    public string? Purpose { get; set; }
}

/// <summary>
/// Opt-in behavior for C3 account screens. The defaults are deliberately the original C1 POS
/// behavior: explicit split parts, no automatic Credit, no Goods and no single-wallet restriction.
/// A caller opts in explicitly so an old direct route cannot acquire a new financial rule silently.
/// </summary>
public sealed class PaymentPlanOptions
{
    /// <summary>Fill only a missing Credit remainder; never rewrite an entered Credit part.</summary>
    public bool AutoFillCredit { get; set; }

    /// <summary>Allow Goods as a split part for a supplier return or Doctor goods account.</summary>
    public bool AllowGoods { get; set; }

    /// <summary>Require every online part in one split to use the same wallet.</summary>
    public bool SingleWallet { get; set; }
}

/// <summary>The result of pure validation; no database or other write is performed.</summary>
public sealed class PaymentPlanValidationResult
{
    public bool IsValid { get; init; }

    /// <summary>Canonical route when the input route is recognized; otherwise null.</summary>
    public string? Route { get; init; }

    /// <summary>Total of the explicitly supplied positive parts (or the direct total).</summary>
    public long PartsTotalPaisa { get; init; }

    /// <summary>Bill total minus parts total. A nonzero value is never silently repaired.</summary>
    public long RemainingPaisa { get; init; }

    /// <summary>Normalized logical parts. The input plan is never mutated.</summary>
    public IReadOnlyList<PaymentPart> Parts { get; init; } = Array.Empty<PaymentPart>();

    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    /// <summary>True only when validation passes and no bill amount remains uncovered.</summary>
    public bool CanPost => IsValid && RemainingPaisa == 0;
}

public sealed class PaymentPlanValidationRecord
{
    /// <summary>Stable source label for a read-only report, for example sale:12 or purchase:4.</summary>
    public string Source { get; set; } = string.Empty;

    public PaymentPlan? Plan { get; set; }
}
