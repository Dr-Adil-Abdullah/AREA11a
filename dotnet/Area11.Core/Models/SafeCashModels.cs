using System.Globalization;
using System.Text.Json;
using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>Owner-entered count used to initialize the Safe once.</summary>
public sealed class SafeOpeningInput
{
    public int VerifiedByUserId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    /// <summary>Rupee denomination to note-count pairs, for example 500 =&gt; 4.</summary>
    public Dictionary<int, int> DenominationCounts { get; set; } = new();
    /// <summary>Optional image bytes copied into the database and included in backups.</summary>
    public byte[]? PhotoBytes { get; set; }
}

public sealed class SafeVerifierCandidate
{
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsDesignated { get; set; }
    public bool IsManager => string.Equals(Role, "manager", StringComparison.OrdinalIgnoreCase);
    public bool CanVerify => IsManager || IsDesignated;
    public string DisplayName => Name + " · " + (IsManager ? "Supervisor" : IsDesignated ? "Owner-nominated" : "not nominated");
}

public sealed class CashDrawingBalance
{
    public int Id { get; set; }
    public string Date { get; set; } = string.Empty;
    public long OriginalPaisa { get; set; }
    public long ReversedPaisa { get; set; }
    public long RemainingPaisa { get; set; }
    public string Note { get; set; } = string.Empty;
    public string RemainingLabel => Money.Format(RemainingPaisa);
    public string DisplayLabel => "Drawing #" + Id + " · remaining " + RemainingLabel + " · " + Date;
}

public sealed class SafeOpening
{
    public int Id { get; set; }
    public long OpeningPaisa { get; set; }
    public string DenominationCountsJson { get; set; } = "{}";
    public string Reason { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public int CountedById { get; set; }
    public string CountedByName { get; set; } = string.Empty;
    public int VerifiedById { get; set; }
    public string VerifiedByName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public bool HasPhoto { get; set; }
    public string OpeningLabel => Money.Format(OpeningPaisa);
    public string WhenLabel => CreatedAt;
    public string DenominationsLabel
    {
        get
        {
            try
            {
                var counts = JsonSerializer.Deserialize<Dictionary<int, int>>(DenominationCountsJson);
                return counts is { Count: > 0 } ? SafeCashLabels.DenominationSummary(counts) : "No denomination details";
            }
            catch (JsonException) { return "Denomination details could not be read"; }
        }
    }
    public string VerifierSummary => "Counted by " + CountedByName + " · verified by " + VerifiedByName;
    public string PhotoLabel => HasPhoto ? "Optional photo attached" : "No photo attached";
}

public sealed class SafeCashOverview
{
    public bool IsInitialized { get; set; }
    public long BalancePaisa { get; set; }
    public SafeOpening? Opening { get; set; }
    public List<SafeVariance> Variances { get; set; } = new();
    public List<SafeCashLedgerEntry> Ledger { get; set; } = new();
    public string BalanceLabel => Money.Format(BalancePaisa);
}

public sealed class SafeCashLedgerEntry
{
    public int Id { get; set; }
    public string Kind { get; set; } = string.Empty;
    public long AmountPaisa { get; set; }
    public long BalanceAfterPaisa { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public int? RelatedId { get; set; }
    public string AmountLabel => Money.Format(AmountPaisa);
    public string BalanceLabel => Money.Format(BalanceAfterPaisa);
    public string KindLabel => Kind switch
    {
        "opening" => "Verified opening",
        "cash_drop" => "Cash Drop from drawer",
        "drawer_withdrawal" => "Safe to drawer",
        "variance_adjustment" => "Linked variance adjustment",
        _ => Kind
    };
}

public sealed class SafeVarianceInput
{
    public long CountedPaisa { get; set; }
    public string ReasonCode { get; set; } = string.Empty;
    public string? Note { get; set; }
}

public sealed class SafeVariance
{
    public int Id { get; set; }
    public long ExpectedPaisa { get; set; }
    public long CountedPaisa { get; set; }
    public long DifferencePaisa { get; set; }
    public string ReasonCode { get; set; } = string.Empty;
    public string? Note { get; set; }
    public int CountedById { get; set; }
    public string CountedByName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string? ResolutionAction { get; set; }
    public string? ResolutionReason { get; set; }
    public string? ResolutionNote { get; set; }
    public string? DecidedByName { get; set; }
    public string? ResolvedAt { get; set; }
    public int? AdjustmentEntryId { get; set; }
    public int? RecountVarianceId { get; set; }
    public bool IsOpen { get; set; }
    public string ExpectedLabel => Money.Format(ExpectedPaisa);
    public string CountedLabel => Money.Format(CountedPaisa);
    public string DifferenceLabel => Money.Format(DifferencePaisa);
    public string ReasonLabel => SafeVarianceReasons.Label(ReasonCode);
    public string StatusLabel => DifferencePaisa == 0 ? "Exact" : IsOpen ? "Open" : ResolutionAction switch
    {
        "adjust" => "Adjusted",
        "recount" => "Recounted",
        _ => "Open for investigation"
    };
}

public sealed class SafeVarianceResolutionInput
{
    public int VarianceId { get; set; }
    /// <summary>adjust | investigate | recount.</summary>
    public string Action { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string? Note { get; set; }
    public SafeVarianceInput? Recount { get; set; }
}

public static class SafeVarianceReasons
{
    public static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["counting_error"] = "گنتی میں غلطی",
        ["theft_missing"] = "چوری / گمشدگی",
        ["document_error"] = "دستاویز کی غلطی",
        ["unknown"] = "نامعلوم",
        ["other"] = "دیگر"
    };

    public static bool IsKnown(string? code) => !string.IsNullOrWhiteSpace(code) && Labels.ContainsKey(code.Trim());
    public static string Label(string? code) => code is not null && Labels.TryGetValue(code, out var label) ? label : "نامعلوم وجہ";
}

/// <summary>One independently reported cash-in or Safe movement, never an expense/drawing rewrite.</summary>
public sealed class CashMovementInput
{
    /// <summary>capital_injection | drawing_reversal | safe_withdrawal | cash_drop.</summary>
    public string Kind { get; set; } = string.Empty;
    public long AmountPaisa { get; set; }
    public int? DrawingId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
}

public sealed class CashMovementResult
{
    public int Id { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string OperationId { get; set; } = string.Empty;
    public int ShiftId { get; set; }
    public long AmountPaisa { get; set; }
    public long DrawerEffectPaisa { get; set; }
    public long SafeBalancePaisa { get; set; }
    public long? SafeBalanceAfterPaisa { get; set; }
    public string Date { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public string KindLabel => Kind switch
    {
        "capital_injection" => "Owner Capital Injection",
        "drawing_reversal" => "Drawing Reversal",
        "safe_withdrawal" => "Safe to drawer",
        "cash_drop" => "Cash Drop to Safe",
        _ => Kind
    };
    public string AmountLabel => Money.Format(AmountPaisa);
    public string DrawerEffectLabel => Money.Format(DrawerEffectPaisa);
    public string SafeBalanceLabel => Money.Format(SafeBalancePaisa);
    public string SafeBalanceAfterLabel => SafeBalanceAfterPaisa is long balance ? Money.Format(balance) : "—";
    public string DrawerEffectText => DrawerEffectPaisa < 0 ? "−" + Money.Format(-DrawerEffectPaisa) : "+" + Money.Format(DrawerEffectPaisa);
}

public static class CashMovementKinds
{
    public const string CapitalInjection = "capital_injection";
    public const string DrawingReversal = "drawing_reversal";
    public const string SafeWithdrawal = "safe_withdrawal";
    public const string CashDrop = "cash_drop";
}

public static class SafeCashLabels
{
    public static string DenominationSummary(IReadOnlyDictionary<int, int> counts) => string.Join(", ",
        counts.OrderByDescending(pair => pair.Key)
            .Select(pair => pair.Key.ToString(CultureInfo.InvariantCulture) + " × " + pair.Value.ToString(CultureInfo.InvariantCulture)));
}
