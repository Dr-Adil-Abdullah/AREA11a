using System.Globalization;
using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>One Doctor's point activity for a calendar month plus the no-expiry carried balance.</summary>
public sealed class DoctorMonthlyPointsRow
{
    public int DoctorId { get; set; }
    public string DoctorName { get; set; } = string.Empty;
    public long EligibleNetValuePaisa { get; set; }
    public long ReversedNetRxValuePaisa { get; set; }
    public long AccruedPointsCenti { get; set; }
    public long ReversedPointsCenti { get; set; }
    public long PaidPointsCenti { get; set; }
    public long MonthNetPointsCenti => AccruedPointsCenti - ReversedPointsCenti - PaidPointsCenti;
    public long BalancePointsCenti { get; set; }

    public string EligibleNetValueText => Money.Format(EligibleNetValuePaisa);
    public string ReversedNetRxValueText => Money.Format(ReversedNetRxValuePaisa);
    public string AccruedText => Points(AccruedPointsCenti);
    public string ReversedText => Points(ReversedPointsCenti);
    public string PaidText => Points(PaidPointsCenti);
    public string MonthNetText => Points(MonthNetPointsCenti);
    public string BalanceText => Points(BalancePointsCenti);

    private static string Points(long centi) => (centi / 100m).ToString("0.00", CultureInfo.InvariantCulture);
}

/// <summary>Owner's review queue and immutable payout history for one 500-point milestone.</summary>
public sealed class DoctorBonusRow
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public string DoctorName { get; set; } = string.Empty;
    public long PointsCenti { get; set; }
    public long AmountPaisa { get; set; }
    public string Status { get; set; } = "pending";
    public string CreatedAt { get; set; } = string.Empty;
    public string CreatedByName { get; set; } = string.Empty;
    public string? ApprovedAt { get; set; }
    public string? ApprovedByName { get; set; }
    public string? PaidAt { get; set; }
    public string? PaidByName { get; set; }
    public string? Method { get; set; }
    public string? Tag { get; set; }
    public long BalancePointsCenti { get; set; }

    public string PointsText => (PointsCenti / 100m).ToString("0.00", CultureInfo.InvariantCulture);
    public string AmountText => Money.Format(AmountPaisa);
    public string BalanceText => (BalancePointsCenti / 100m).ToString("0.00", CultureInfo.InvariantCulture);
    public string StatusLabel => Status switch
    {
        "pending" => "Pending review",
        "approved" => "Approved · awaiting payout",
        "paid" => "Paid",
        _ => Status
    };
    public string MethodLabel => string.IsNullOrWhiteSpace(Method)
        ? "—"
        : Method + (string.IsNullOrWhiteSpace(Tag) ? string.Empty : " · " + Tag);
}

/// <summary>What the Owner sees after one approved bonus has actually been paid.</summary>
public sealed class DoctorBonusPaymentResult
{
    public int BonusId { get; init; }
    public int PaymentId { get; init; }
    public int DoctorId { get; init; }
    public string DoctorName { get; init; } = string.Empty;
    public string Method { get; init; } = string.Empty;
    public string? Tag { get; init; }
    public long AmountPaisa { get; init; }
    public int? ShiftId { get; init; }
    public List<string> Warnings { get; init; } = new();
}
