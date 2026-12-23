using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>One line of a customer's khata book: a bill that added debt, money received, or a return.</summary>
public sealed class LedgerLine
{
    public string Date { get; set; } = string.Empty;

    /// <summary>bill | collection | return | cash_bill</summary>
    public string Kind { get; set; } = "bill";

    /// <summary>The document number: INV-0001, RET-0002, or the payment number for a collection.</summary>
    public string Code { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>True when this bill has an unresolved linked SaleDispute; the marker is read-only.</summary>
    public bool IsDisputed { get; set; }

    /// <summary>Money added to the khata (a credit bill).</summary>
    public long DebitPaisa { get; set; }

    /// <summary>Money taken off the khata (a collection or a return's credit part).</summary>
    public long CreditPaisa { get; set; }

    /// <summary>The balance after this line - the number the customer reads.</summary>
    public long RunningPaisa { get; set; }

    public string DebitLabel => DebitPaisa == 0 ? string.Empty : Money.Format(DebitPaisa);

    public string CreditLabel => CreditPaisa == 0 ? string.Empty : Money.Format(CreditPaisa);

    public string RunningLabel => Money.Format(RunningPaisa);

    public string DateLabel => string.IsNullOrWhiteSpace(Date) || Date.Length < 16 ? Date : Date[..16];

    /// <summary>"10-21 10:05" - the date without the year, so a movement fits on one 58 mm line.</summary>
    public string SlipDate => DateLabel.Length >= 11 ? DateLabel[5..] : DateLabel;

    public string KindLabel => Kind switch
    {
        "opening" => "Opening balance",
        "collection" => "Money received",
        "return" => "Return (khata)",
        "void_offset" => "Voided bill (khata cleared)",
        "dispute_writeoff" => "Dispute write-off (non-cash)",
        "cash_bill" => "Bill (cash)",
        "void_bill" => "Bill (voided)",
        "reversed_bill" => "Bill (reversed)",
        _ => "Credit bill"
    };
}

/// <summary>The numbers at the top of a customer's page.</summary>
public sealed class CustomerSummary
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Phone2 { get; set; }

    /// <summary>Separate multiline contact address; it is never derived from notes or PlaceText.</summary>
    public string? Address { get; set; }

    public string? Category { get; set; }

    /// <summary>True for the owner's customer account; the flag never means VIP pricing.</summary>
    public bool IsOwner { get; set; }

    public long CreditLimitPaisa { get; set; }

    /// <summary>
    /// What the customer already owed when the shop moved to Area11 (F-37). It is part of the khata,
    /// not a note beside it: the page starts its running total here, or "Books match" would be a lie
    /// on the first day.
    /// </summary>
    public long OpeningPaisa { get; set; }

    public long BalancePaisa { get; set; }

    public int LoyaltyPoints { get; set; }

    public int Stars { get; set; } = 1;

    /// <summary>
    /// The customer's area, already turned into words (owner's point D, 2026-12-03): the name, or
    /// the name plus "put away", or "Place not set" for every record saved before the list existed.
    /// It is a string here on purpose - the page must not run a query per row.
    /// </summary>
    public string? PlaceText { get; set; }

    /// <summary>The place id, so the editor opens on the right line. 0 when nothing is set.</summary>
    public int PlaceId { get; set; }

    /// <summary>Raw name from the join - turned into <see cref="PlaceText"/> before the page sees it.</summary>
    public string? PlaceName { get; set; }

    /// <summary>1 when the joined place is still offered in the dropdown.</summary>
    public int PlaceActive { get; set; } = 1;

    public int BillsCount { get; set; }

    public long LifetimePaisa { get; set; }

    /// <summary>Explicit profit is masked in denied service results; stored money is unchanged.</summary>
    public long ProfitPaisa { get; set; }

    public bool ProfitKnown { get; set; }

    public long ReturnsPaisa { get; set; }

    public string? LastBillDate { get; set; }

    public string BalanceText => Money.Format(BalancePaisa);

    public string LimitText => CreditLimitPaisa <= 0 ? "0 (no new credit)" : Money.Format(CreditLimitPaisa);

    public string LifetimeText => Money.Format(LifetimePaisa);

    public string ProfitText => ProfitKnown ? Money.Format(ProfitPaisa) : "hidden";

    public string ReturnsText => Money.Format(ReturnsPaisa);

    public string StarsLabel => new string('*', Math.Clamp(Stars, 1, 5)) + new string('.', 5 - Math.Clamp(Stars, 1, 5));

    /// <summary>"VIP", "Very good", "Good", "Regular", "New" - the word behind the stars (F-40).</summary>
    public string TitleLabel => Loyalty.Title(Stars);

    /// <summary>"320 points = Rs 320" and the whole sentence the counter needs.</summary>
    public string PointsLabel => LoyaltyPoints <= 0
        ? "no points yet"
        : LoyaltyPoints + " point(s) - " + Loyalty.ValueText(LoyaltyPoints) + " to spend";

    public string CategoryLabel => (Category ?? "normal").ToLowerInvariant() switch
    {
        "vip" => "VIP",
        "doctor" => "Doctor",
        _ => "Normal"
    };

    /// <summary>What the row says about the khata - the words the cashier uses.</summary>
    public string CreditStateLabel
    {
        get
        {
            if (BalancePaisa < 0)
            {
                return Money.Format(-BalancePaisa) + " advance with us";
            }

            if (BalancePaisa == 0)
            {
                return "clear";
            }

            var limit = Math.Max(0, CreditLimitPaisa);
            return BalancePaisa > limit
                ? Money.Format(BalancePaisa) + " - OVER the limit"
                : Money.Format(BalancePaisa) + " of " + Money.Format(limit);
        }
    }

    public string PhoneLabel => string.IsNullOrWhiteSpace(Phone) ? "-" : Phone!;

    /// <summary>Both optional contact numbers, shown on separate lines without changing the primary label.</summary>
    public string ContactLabel
    {
        get
        {
            var phones = new[] { Phone, Phone2 }
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value!.Trim())
                .ToList();
            return phones.Count == 0 ? "-" : string.Join(Environment.NewLine, phones);
        }
    }

    public string AddressLabel => string.IsNullOrWhiteSpace(Address) ? string.Empty : Address!.Trim();

    public string LastBillLabel => string.IsNullOrWhiteSpace(LastBillDate)
        ? "never bought"
        : LastBillDate!.Length >= 10 ? LastBillDate![..10] : LastBillDate!;
}

/// <summary>A customer's whole page: numbers, every movement, and whether the books agree.</summary>
public sealed class CustomerPage
{
    public CustomerSummary Summary { get; set; } = new();

    public List<LedgerLine> Lines { get; init; } = new();

    /// <summary>What the movements add up to, computed line by line with the same clamps as the app.</summary>
    public long ExpectedPaisa { get; set; }

    /// <summary>What is stored in `customers.balance_paisa`.</summary>
    public long StoredPaisa { get; set; }

    public long DifferencePaisa => StoredPaisa - ExpectedPaisa;

    public bool BooksMatch => DifferencePaisa == 0;

    public string BooksLabel => BooksMatch
        ? "Books match - every rupee of the khata is explained"
        : "MISMATCH: the stored khata is " + Money.Format(DifferencePaisa) + " away from its history";
}

/// <summary>What the cashier reads after money is received.</summary>
public sealed class CollectionResult
{
    public int PaymentId { get; set; }

    public long AmountPaisa { get; set; }

    public long NewBalancePaisa { get; set; }

    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Set only when the customer handed over MORE than he owed (Part 5): the extra is his advance,
    /// and the receipt says so in words rather than leaving him to work out a negative balance.
    /// </summary>
    public string? AdvanceNote { get; set; }
}
