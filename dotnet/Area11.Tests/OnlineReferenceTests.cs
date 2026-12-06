using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Part 3 of the online-money work: the transaction id.
///
/// The owner's words for this point were short and exact: **"transaction id is only a warning -
/// 600 + 400 is fine, 600 + 600 is a hard warning."** That single sentence carries three rules, and
/// this file pins all three:
///
///   1. **Two ids on one bill are normal** ("600 + 400"): two wallets, two transfers, one bill.
///   2. **The same id twice is the fault** ("600 + 600"): one transfer cannot arrive twice.
///   3. **It never stops the money**: the bill is saved and the row is written - but the duplicate
///      is not stored, and the counter says which number repeated.
///
/// The reading is deliberately about **numbers**, not about the text: a cashier types "600,400",
/// "600 + 400" and "600|400" for the same thing, so a rule that only understood one of them would
/// warn on the wrong bills and stay silent on the right ones.
/// </summary>
public sealed class OnlineReferenceTests
{
    // ---------------------------- the reading itself ----------------------------

    [Theory]
    [InlineData("600", 1)]
    [InlineData("600+400", 2)]
    [InlineData("600,400", 2)]
    [InlineData("600 + 400", 2)]
    [InlineData("600|400", 2)]
    [InlineData("600-400", 2)]
    [InlineData("AB12", 1)]
    [InlineData("", 0)]
    public void ReadingCountsTheTransfersExactlyAsTheyWereTyped(string text, int expectedParts)
    {
        Assert.Equal(expectedParts, OnlineReference.Read(text).Parts.Count);
    }

    [Fact]
    public void TwoDifferentIdsAreNotAWarning_EvenWhenTheyLookDifferent()
    {
        // "600 + 400" is the owner's own example of a normal bill. If this ever warns, the counter
        // cries wolf on the commonest split in a shop.
        var reading = OnlineReference.Read("600 + 400");

        Assert.False(reading.HasRepeat);
        Assert.Equal(new[] { "600", "400" }, reading.DistinctParts);
        Assert.Equal("600+400", OnlineReference.Normalise("600 + 400"));
    }

    [Fact]
    public void TheSameIdTwiceIsTheHardWarning_AndItNamesTheNumber()
    {
        var reading = OnlineReference.Read("600 + 600");

        Assert.True(reading.HasRepeat);
        Assert.Equal(new[] { "600" }, reading.RepeatedParts);

        // A message without the number is a rumour: the cashier cannot look for anything.
        var message = OnlineReference.RepeatedMessage(reading);
        Assert.Contains("600", message);
        Assert.Contains("more than once", message);
    }

    [Fact]
    public void ALetterOnlyCodeIsOneReference_NotManyWords()
    {
        // A bank's letter code has no numbers to repeat. Splitting it on its spaces would invent
        // parts the owner never wrote, and then a repeat would be impossible to explain.
        var reading = OnlineReference.Read("TXNBANK REF");

        Assert.False(reading.HasRepeat);
        Assert.Single(reading.Parts);
        Assert.Equal("TXNBANK REF", reading.Parts[0]);
    }

    [Fact]
    public void TheStoredReferenceNeverKeepsTheSameNumberTwice_AndStaysPrintable()
    {
        // The row records what was received. Keeping "600+600" would make the row itself claim the
        // same transfer arrived twice.
        Assert.Equal("600+400", OnlineReference.Normalise("600,400"));
        Assert.Equal("600", OnlineReference.Normalise("600 + 600"));
        Assert.Null(OnlineReference.Normalise("   "));
        Assert.Equal(OnlineReference.MaxLength, OnlineReference.Normalise(new string('7', 90))!.Length);
    }

    // ---------------------------- on a real bill ----------------------------

    private static SaleInput SplitOnline(int productId, long cash, long online, string? reference)
    {
        var input = TestData.Cart(productId);
        input.PaymentMethod = "split";
        input.Payments = new List<SalePaymentInput>
        {
            new() { Method = "cash", AmountPaisa = cash },
            new() { Method = "online", AmountPaisa = online, Tag = OnlineLedgerService.Easypaisa, TransactionRef = reference }
        };

        return input;
    }

    [Fact]
    public void ARealBillKeepsItsTransactionIdOnTheOnlineLine()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var bill = TestData.Sales(test).Create(
            SplitOnline(product, 15000, 15000, "600+400"), TestData.Owner);

        Assert.True(bill.Ok, bill.Error);

        using var connection = test.Database.Open();
        var stored = test.Database.QuerySingle<string>(connection,
            "SELECT txn_ref FROM online_entries WHERE sale_id = @id;", new { id = bill.Value!.SaleId });

        Assert.Equal("600+400", stored);

        // Two transfers and one bill is not a warning: this is the owner's "fine" case.
        Assert.Empty(bill.Value.Warnings);
    }

    [Fact]
    public void TheDuplicateIdIsAWarningAndTheBillStillSaves()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        // "600 + 600" - the owner's hard warning. The money is real (he typed it), so the bill must
        // save; what must not happen is a stored row that claims the same transfer twice.
        var bill = TestData.Sales(test).Create(
            SplitOnline(product, 15000, 15000, "600 + 600"), TestData.Owner);

        Assert.True(bill.Ok, bill.Error);
        Assert.Contains(bill.Value!.Warnings, warning => warning.Contains("600") && warning.Contains("more than once"));

        using var connection = test.Database.Open();
        var stored = test.Database.QuerySingle<string>(connection,
            "SELECT txn_ref FROM online_entries WHERE sale_id = @id;", new { id = bill.Value.SaleId });
        var paid = test.Database.Scalar(connection,
            "SELECT paid_paisa FROM sales WHERE id = @id;", new { id = bill.Value.SaleId });

        Assert.Equal("600", stored);
        Assert.Equal("30000", Convert.ToString(paid));
    }

    [Fact]
    public void ACashBillWithNoReferenceWritesNothingAndSaysNothing()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var bill = TestData.Sales(test).Create(TestData.Cart(product), TestData.Owner);

        Assert.True(bill.Ok, bill.Error);
        Assert.Empty(bill.Value!.Warnings);

        using var connection = test.Database.Open();
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM online_entries WHERE txn_ref IS NOT NULL;") ?? 0L));
    }
}
