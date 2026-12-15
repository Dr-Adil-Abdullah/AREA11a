using System.Globalization;
using Area11.Core.Utils;

namespace Area11.Core.Models;

public enum ExternalPeriodChoice { Day, SevenDays, Custom }

/// <summary>
/// The words a person reads when the dates are not usable (owner's part H, 2026-12-03):
///   * an empty box is ONE sentence - "choose both dates";
///   * a reversed range is a DIFFERENT sentence - "the last date cannot be before the first";
///   * a valid range with no records is NOT a date error at all - it says what was missing,
///     "no purchase in this period" or "no sale in this period".
/// All three live here so the dialog and the tests cannot drift apart, and so an empty period
/// can never be reported as an invalid date.
/// </summary>
public static class ExternalPeriodWords
{
    public const string ChooseBothDates = "دونوں تاریخیں منتخب کریں۔";

    public const string LastBeforeFirst = "آخری تاریخ پہلی سے پہلے نہیں ہو سکتی۔";

    public const string AfterToday = "آج کے بعد کی تاریخ منتخب نہیں کی جا سکتی۔";

    public const string NoPurchases = "اس مدت میں کوئی پرچیز نہیں۔";

    public const string NoSales = "اس مدت میں کوئی سیل نہیں۔";

    /// <summary>What an empty statement says: the words follow the BOOK being read, not a generic phrase.</summary>
    public static string NothingInPeriod(bool supplier) => supplier ? NoPurchases : NoSales;
}

/// <summary>Inclusive, explicit dates. No null/all-time form. AsOfDate fixes the third section.</summary>
public sealed class ExternalDocumentPeriod
{
    private ExternalDocumentPeriod(DateOnly start, DateOnly end, DateOnly today)
    { Start = start; End = end; AsOf = today; }
    public DateOnly Start { get; }
    public DateOnly End { get; }
    public DateOnly AsOf { get; }
    public string FromDate => Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string ToDate => End.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string AsOfDate => AsOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string UntilDate => End.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string AfterToday => AsOf.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string Label => FromDate + " to " + ToDate;

    /// <summary>
    /// The owner's defaults (part H): the chosen period starts **today** for a day, is **the last
    /// seven days ending today** for a week, and is **the first of this month to today** for a
    /// month. Nothing is remembered from an earlier document - every statement asks again - so the
    /// defaults are worked out fresh from today's date each time.
    /// </summary>
    public static (DateOnly Start, DateOnly End) Defaults(ExternalPeriodChoice choice, DateOnly today) =>
        choice switch
        {
            ExternalPeriodChoice.SevenDays => (today.AddDays(-6), today),
            // A "month" is the owner's third case ("the 1st of this month through today"). The
            // existing day/week/custom list has no month entry, so the month is offered as a
            // separate button that fills these two dates and leaves the choice on "custom".
            _ => (today, today)
        };

    /// <summary>
    /// The month default: the 1st of the current month through today - the owner's third case. It is
    /// a separate door because the day/week/custom list has no month entry; choosing it fills both
    /// boxes and the person can still change either one.
    /// </summary>
    public static (DateOnly Start, DateOnly End) MonthDefaults(DateOnly today) =>
        (new DateOnly(today.Year, today.Month, 1), today);

    /// <summary>
    /// What the date boxes should hold for a chosen period: the three owner's defaults above, or -
    /// for a custom range - whatever the person typed, checked. Returns the words to show instead of
    /// a period when the dates are not usable, so the three failures are never one message.
    /// </summary>
    public static ServiceResult<ExternalDocumentPeriod> FromBoxes(ExternalPeriodChoice choice, DateOnly today,
        DateOnly? start, DateOnly? end)
    {
        if (start is null || end is null)
        {
            return ServiceResult<ExternalDocumentPeriod>.Fail(ExternalPeriodWords.ChooseBothDates);
        }

        if (start.Value > end.Value)
        {
            return ServiceResult<ExternalDocumentPeriod>.Fail(ExternalPeriodWords.LastBeforeFirst);
        }

        if (end.Value > today)
        {
            return ServiceResult<ExternalDocumentPeriod>.Fail(ExternalPeriodWords.AfterToday);
        }

        return Choose(choice, start.Value, end.Value, today);
    }

    public static ServiceResult<ExternalDocumentPeriod> Choose(ExternalPeriodChoice choice, DateOnly start, DateOnly end, DateOnly today)
    {
        if (!Enum.IsDefined(choice)) return ServiceResult<ExternalDocumentPeriod>.Fail("Choose a day, seven days or custom dates.");
        if (today == DateOnly.MaxValue || end > today)
            return ServiceResult<ExternalDocumentPeriod>.Fail("Choose dates no later than today.");
        if (choice == ExternalPeriodChoice.Day) start = end;
        if (choice == ExternalPeriodChoice.SevenDays)
        {
            if (end.DayNumber < 6) return ServiceResult<ExternalDocumentPeriod>.Fail("Seven days would run before the first valid date.");
            start = end.AddDays(-6);
        }
        if (start > end) return ServiceResult<ExternalDocumentPeriod>.Fail("The start date must not be after the end date.");
        return ServiceResult<ExternalDocumentPeriod>.Success(new ExternalDocumentPeriod(start, end, today));
    }
}

/// <summary>Allowlisted external goods only; no internal history/summary object is retained.</summary>
public sealed class ExternalGoodsLine
{
    public string Name { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public string Unit { get; set; } = string.Empty;
    public long? RatePaisa { get; set; }
    public long? AmountPaisa { get; set; }
}

public sealed class ExternalAccountEntry
{
    public string Date { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public long AmountPaisa { get; init; }
    public long AccountChangePaisa { get; init; }
    public IReadOnlyList<ExternalGoodsLine> Goods { get; init; } = Array.Empty<ExternalGoodsLine>();
}

/// <summary>Three-section external account data. Before/after details do not cross this boundary.
/// Bill/return/payment amounts are distinct from their effect on debt (cash bills/refunds, clamps).
/// It cannot retain CustomerPage, SupplierPage, report totals or any hidden financial fields.</summary>
public sealed class ExternalAccountStatement
{
    public ExternalDocumentPeriod Period { get; init; } = null!;
    public string Name { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public bool IsSupplier { get; init; }
    public long PreviousBalancePaisa { get; init; }
    public long SubsequentChangePaisa { get; init; }
    public long BillsPaisa { get; init; }
    public long ReturnsPaisa { get; init; }
    public long PaymentsPaisa { get; init; }
    public long SelectedChangePaisa { get; init; }
    public bool HistoryNeedsReview { get; init; }
    public IReadOnlyList<ExternalAccountEntry> Entries { get; init; } = Array.Empty<ExternalAccountEntry>();
}

public sealed class ExternalSalesSummary
{
    public ExternalDocumentPeriod Period { get; init; } = null!;
    public int Bills { get; set; }
    public long SalesPaisa { get; set; }
    public long RefundsPaisa { get; set; }
    public long DiscountPaisa { get; set; }
    public long CreditPaisa { get; set; }
    public long NetSalesPaisa => checked(SalesPaisa - RefundsPaisa);
}

public sealed class ExternalProductEntry
{
    public string Date { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Partner { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public long? RatePaisa { get; set; }
    public long? AmountPaisa { get; set; }
}

public sealed class ExternalProductHistory
{
    public ExternalDocumentPeriod Period { get; init; } = null!;
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<ExternalProductEntry> Entries { get; init; } = Array.Empty<ExternalProductEntry>();
}
