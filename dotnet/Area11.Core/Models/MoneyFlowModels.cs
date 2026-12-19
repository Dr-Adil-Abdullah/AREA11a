using System.Globalization;
using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>The pocket an actual movement touched. Card is intentionally not a flow channel.</summary>
public enum MoneyFlowChannel
{
    Cash = 0,
    Online = 1
}

/// <summary>Direction in the owning book; transfers and opening balances are not external flow.</summary>
public enum MoneyFlowDirection
{
    In = 0,
    Out = 1,
    TransferIn = 2,
    TransferOut = 3,
    Opening = 4
}

/// <summary>Stable filter identities used by the Money Flow quick filters.</summary>
public static class MoneyFlowFilters
{
    public const string All = "all";
    public const string Returns = "returns";
    public const string Expenses = "expenses";
    public const string KhataAdvance = "khata-advance";
    public const string SafeTransfers = "safe-transfers";
    public const string ShiftAdjustments = "shift-adjustments";
    public const string DoctorBonus = "doctor-bonus";
}

/// <summary>One observed movement or a linked internal transfer leg in the selected period.</summary>
public sealed record MoneyFlowMovement
{
    public int Id { get; init; }

    /// <summary>Owning table for the source link (sale, payment, return, expense, shift, Safe...).</summary>
    public string SourceKind { get; init; } = string.Empty;

    public int SourceId { get; init; }

    public string SourceLabel { get; init; } = string.Empty;

    public string Date { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    /// <summary>Bucket identity: drawer, safe, or wallet:&lt;tag&gt;.</summary>
    public string BucketKey { get; init; } = "drawer";

    /// <summary>Quick-filter identity from <see cref="MoneyFlowFilters"/>.</summary>
    public string FilterKey { get; init; } = MoneyFlowFilters.All;

    public MoneyFlowChannel Channel { get; init; }

    public string WalletTag { get; init; } = string.Empty;

    public int? ShiftId { get; init; }

    public string ShiftLabel => ShiftId is int shiftId ? "Shift #" + shiftId : "No shift id";

    public bool IsShiftVariance { get; init; }

    /// <summary>Shared identifier for the two online transfer legs and their separately recorded fee.</summary>
    public string TransferId { get; init; } = string.Empty;

    public MoneyFlowDirection Direction { get; init; }

    /// <summary>Positive magnitude. Direction is explicit and never encoded as a negative amount.</summary>
    public long AmountPaisa { get; init; }

    /// <summary>True for drawer-to-Safe or wallet-to-wallet legs. Those rows stay visible but net to zero.</summary>
    public bool IsInternal { get; init; }

    /// <summary>True for an online row whose sender has not confirmed the movement yet.</summary>
    public bool IsPending { get; init; }

    /// <summary>Only confirmed, external movements contribute to the period totals.</summary>
    public bool CountsInTotals { get; init; }

    /// <summary>Reconstructed bucket balance immediately before this recorded movement.</summary>
    public long? BalanceBeforePaisa { get; init; }

    /// <summary>Reconstructed bucket balance immediately after this recorded movement.</summary>
    public long? BalanceAfterPaisa { get; init; }

    public long InPaisa => Direction is MoneyFlowDirection.In or MoneyFlowDirection.TransferIn
        ? AmountPaisa : 0;

    public long OutPaisa => Direction is MoneyFlowDirection.Out or MoneyFlowDirection.TransferOut
        ? AmountPaisa : 0;

    public string DateLabel => Date;

    public string SourceDetailsLabel => string.IsNullOrWhiteSpace(SourceLabel)
        ? SourceKind + (SourceId > 0 ? " #" + SourceId : string.Empty)
        : SourceLabel;

    public string WalkLabel => BalanceBeforePaisa is long before && BalanceAfterPaisa is long after
        ? Money.Format(before) + "  →  "
          + (Direction == MoneyFlowDirection.Opening
              ? "Opening " + Money.Format(AmountPaisa)
              : InPaisa > 0 ? "In " + Money.Format(InPaisa) : "Out " + Money.Format(OutPaisa))
          + "  →  " + Money.Format(after)
        : "Balance walk is not available for this record.";

    public string ChannelLabel => Channel == MoneyFlowChannel.Online
        ? "Wallet · " + (string.IsNullOrWhiteSpace(WalletTag) ? "unnamed" : WalletTag)
        : BucketKey == "safe" ? "Safe cash"
            : IsInternal ? "Drawer ↔ Safe" : "Drawer cash";

    public string ReferenceLabel => string.IsNullOrWhiteSpace(TransferId) ? "—" : TransferId;

    public string DirectionLabel => IsPending
        ? Direction switch
        {
            MoneyFlowDirection.In => "Unconfirmed in",
            MoneyFlowDirection.Out => "Unconfirmed out",
            MoneyFlowDirection.TransferIn => "Unconfirmed transfer in",
            MoneyFlowDirection.TransferOut => "Unconfirmed transfer out",
            _ => "Unconfirmed opening balance"
        }
        : Direction switch
        {
            MoneyFlowDirection.In => "In",
            MoneyFlowDirection.Out => "Out",
            MoneyFlowDirection.TransferIn => "Internal in",
            MoneyFlowDirection.TransferOut => "Internal out",
            _ => "Opening balance"
        };

    public string AmountLabel => Direction == MoneyFlowDirection.Opening
        ? Money.Format(AmountPaisa) + " · baseline"
        : Money.Format(AmountPaisa);

    /// <summary>Direction is visible even at a glance, including both signed internal transfer legs.</summary>
    public string SignedAmountLabel => Direction switch
    {
        MoneyFlowDirection.In or MoneyFlowDirection.TransferIn => "+" + Money.Format(AmountPaisa),
        MoneyFlowDirection.Out or MoneyFlowDirection.TransferOut => "-" + Money.Format(AmountPaisa),
        _ => Money.Format(AmountPaisa) + " · baseline"
    };

    public string TreatmentLabel => IsPending
        ? "Not confirmed · outside totals"
        : IsInternal
            ? "Internal transfer · outside totals"
            : CountsInTotals ? "Included in flow totals" : "Outside totals";
}

/// <summary>A reconciliation or variance witness, not a money movement.</summary>
public sealed class MoneyFlowRecord
{
    public int Id { get; init; }

    public string SourceKind { get; init; } = string.Empty;

    public string Date { get; init; } = string.Empty;

    public string EventLabel { get; init; } = string.Empty;

    public string ChannelLabel { get; init; } = string.Empty;

    public int? ShiftId { get; init; }

    public string ShiftLabel => ShiftId is int shiftId ? "Shift #" + shiftId : "No shift id";

    public string FilterKey { get; init; } = MoneyFlowFilters.All;

    public string BreakdownLabel { get; init; } = "—";

    /// <summary>Amount associated with a witness record, without implying it moved through cash or a wallet.</summary>
    public long? RelatedAmountPaisa { get; init; }

    public string RelatedAmountLabel => RelatedAmountPaisa is long amount ? Money.Format(amount) : "—";

    public long ExpectedPaisa { get; init; }

    public long CountedPaisa { get; init; }

    public long DifferencePaisa { get; init; }

    public long? SafeBookAdjustmentPaisa { get; init; }

    public bool IsShiftVariance => DifferencePaisa != 0
        && (EventLabel.StartsWith("Shift ", StringComparison.OrdinalIgnoreCase)
            || EventLabel.StartsWith("Count-only reconciliation", StringComparison.OrdinalIgnoreCase));

    public bool HasVariance => DifferencePaisa != 0;

    public string VarianceLabel => DifferencePaisa switch
    {
        > 0 => "Excess " + Money.Format(DifferencePaisa),
        < 0 => "Short " + Money.Format(-DifferencePaisa),
        _ => "Exact"
    };

    /// <summary>Explains why this witness is shown without implying that its amount moved.</summary>
    public string EffectLabel { get; init; } = "Record only · no cash or wallet movement";

    public string DateLabel => Date;

    public string ExpectedLabel => Money.Format(ExpectedPaisa);

    public string CountedLabel => Money.Format(CountedPaisa);

    public string DifferenceLabel => Money.Format(DifferencePaisa);

    public string SafeBookAdjustmentLabel => SafeBookAdjustmentPaisa is long amount
        ? Money.Format(amount)
        : "—";
}

/// <summary>Current balance of one wallet, retained separately so the Online Wallets card can be opened.</summary>
public sealed class MoneyFlowWalletBalance
{
    public string Tag { get; init; } = string.Empty;

    public long BalancePaisa { get; init; }

    public string BalanceLabel => Money.Format(BalancePaisa);
}

/// <summary>Current bucket balances shown by the four Money Flow cards.</summary>
public sealed class MoneyFlowBuckets
{
    public long DrawerCashPaisa { get; init; }

    public long SafeBalancePaisa { get; init; }

    public long OnlineWalletsPaisa { get; init; }

    public long TotalPaisa => checked(DrawerCashPaisa + SafeBalancePaisa + OnlineWalletsPaisa);

    public List<MoneyFlowWalletBalance> Wallets { get; init; } = new();

    public string DrawerCashLabel => Money.Format(DrawerCashPaisa);

    public string SafeBalanceLabel => Money.Format(SafeBalancePaisa);

    public string OnlineWalletsLabel => Money.Format(OnlineWalletsPaisa);

    public string TotalLabel => Money.Format(TotalPaisa);
}

/// <summary>Period totals from confirmed cash and wallet movement rows only.</summary>
public sealed class MoneyFlowTotals
{
    public long CashInPaisa { get; set; }

    public long CashOutPaisa { get; set; }

    public long OnlineInPaisa { get; set; }

    public long OnlineOutPaisa { get; set; }

    public long MoneyInPaisa => checked(CashInPaisa + OnlineInPaisa);

    public long MoneyOutPaisa => checked(CashOutPaisa + OnlineOutPaisa);

    public long NetPaisa => checked(MoneyInPaisa - MoneyOutPaisa);

    public string CashInLabel => Money.Format(CashInPaisa);

    public string CashOutLabel => Money.Format(CashOutPaisa);

    public string OnlineInLabel => Money.Format(OnlineInPaisa);

    public string OnlineOutLabel => Money.Format(OnlineOutPaisa);

    public string MoneyInLabel => Money.Format(MoneyInPaisa);

    public string MoneyOutLabel => Money.Format(MoneyOutPaisa);

    public string NetLabel => Money.Format(NetPaisa);
}

/// <summary>A coherent, read-only result for Money Flow. Lists and totals come from one snapshot.</summary>
public sealed class MoneyFlowReport
{
    public ReportPeriod Period { get; init; } = new();

    public MoneyFlowTotals Totals { get; init; } = new();

    public MoneyFlowBuckets Buckets { get; init; } = new();

    public List<MoneyFlowMovement> Movements { get; init; } = new();

    public List<MoneyFlowMovement> PendingOnline { get; init; } = new();

    public List<MoneyFlowRecord> ReconciliationRecords { get; init; } = new();

    public bool HasAnyRows => Movements.Count > 0 || PendingOnline.Count > 0 || ReconciliationRecords.Count > 0;

    public string PeriodLabel => Period.Label;

    /// <summary>
    /// A period-scoped export. Full wallet transaction references are deliberately not part of this
    /// model or file; text cells are neutralized against spreadsheet formulas before RFC 4180 quoting.
    /// </summary>
    public string ToCsv()
    {
        var rows = new List<IEnumerable<string?>>();

        foreach (var movement in Movements)
            rows.Add(MovementCsvRow(
                movement.Direction == MoneyFlowDirection.Opening ? "Opening baseline"
                    : movement.IsInternal ? "Internal transfer leg" : "Confirmed movement",
                movement));
        foreach (var movement in PendingOnline)
            rows.Add(MovementCsvRow("Pending wallet entry", movement));
        foreach (var record in ReconciliationRecords)
        {
            rows.Add(new[]
            {
                CsvText("Record"), CsvText(record.Date), CsvText(record.ChannelLabel), string.Empty,
                CsvText(record.EventLabel), string.Empty, string.Empty, CsvText(record.EffectLabel),
                CsvText(record.SourceKind), record.Id.ToString(CultureInfo.InvariantCulture),
                CsvText(record.EventLabel), record.ShiftId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                string.Empty, string.Empty, string.Empty,
                Money.Edit(record.ExpectedPaisa), Money.Edit(record.CountedPaisa), Money.Edit(record.DifferencePaisa),
                record.SafeBookAdjustmentPaisa is long safe ? Money.Edit(safe) : string.Empty,
                CsvText(record.BreakdownLabel),
                record.RelatedAmountPaisa is long related ? Money.Edit(related) : string.Empty
            });
        }

        return CsvWriter.Document(
            new[]
            {
                "Record type", "When", "Channel", "Bucket", "What happened", "Direction", "Amount (Rs)",
                "Treatment", "Source kind", "Source id", "Source", "Shift id", "Transfer id",
                "Balance before (Rs)", "Balance after (Rs)", "Expected (Rs)", "Counted (Rs)",
                "Difference (Rs)", "Safe adjustment (Rs)", "Shift breakdown", "Related amount (Rs)"
            }, rows);
    }

    private static IEnumerable<string?> MovementCsvRow(string kind, MoneyFlowMovement movement) => new[]
    {
        CsvText(kind), CsvText(movement.Date), CsvText(movement.ChannelLabel), CsvText(movement.BucketKey),
        CsvText(movement.Description), CsvText(movement.DirectionLabel), Money.Edit(movement.AmountPaisa),
        CsvText(movement.TreatmentLabel), CsvText(movement.SourceKind),
        movement.SourceId.ToString(CultureInfo.InvariantCulture), CsvText(movement.SourceDetailsLabel),
        movement.ShiftId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, CsvText(movement.TransferId),
        movement.BalanceBeforePaisa is long before ? Money.Edit(before) : string.Empty,
        movement.BalanceAfterPaisa is long after ? Money.Edit(after) : string.Empty,
        string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty
    };

    private static string CsvText(string value)
    {
        var first = value.AsSpan().TrimStart();
        return first.Length > 0 && first[0] is '=' or '+' or '-' or '@' ? "'" + value : value;
    }
}
