using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Part 6 of the online-money work: moving money from one wallet to another (the owner's first
/// piece of Part 6, chosen by him on 2026-11-30: "پہلے ٹرانسفر").
///
/// One test per promise, named in the owner's own terms, so a later change that quietly breaks one
/// of them fails here by name. The four promises:
///
///   * a move is ONE fact with TWO halves plus its own fee, all under one transfer id;
///   * the money never moves twice, and the same id can never be spent again;
///   * no half move survives - if the arrival is refused the departure is gone too (this is the
///     whole reason the service exists instead of two calls to Write);
///   * the wallets it leaves never go below zero, and the fee is counted once, from its own row.
/// </summary>
public sealed class OnlineTransferTests
{
    private static OnlineTransferService Book(TestDatabase t, OperationIdentityService? identity = null) =>
        new(t.Database, t.Audit, t.Log, new OnlineLedgerService(t.Database, t.Audit, t.Log), identity);

    /// <summary>Money already in a wallet, written the same way the program writes an opening.</summary>
    private static void Opening(TestDatabase t, string tag, long paisa)
    {
        using var connection = t.Database.Open();
        Assert.True(new OnlineLedgerService(t.Database, t.Audit, t.Log).Write(connection, TestData.Owner,
            new OnlineLedgerService.Line
            {
                Tag = tag, Direction = "opening", AmountPaisa = paisa, Cause = "opening"
            }).Ok);
    }

    private static long Count(TestDatabase t, string sql) =>
        Convert.ToInt64(t.Database.Scalar(t.Database.Open(), sql) ?? -1L);

    private static long Balance(TestDatabase t, string tag)
    {
        using var connection = t.Database.Open();
        return new OnlineLedgerService(t.Database, t.Audit, t.Log).BalancePaisa(connection, tag);
    }

    // ---------------------------------------------------------------- the move

    [Fact]
    public void AMoveWritesBothHalvesAndTheFeeUnderOneId()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);   // Rs 1000

        var moved = Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 60000,                             // Rs 600
            FeePaisa = 500                                    // Rs 5
        });

        Assert.True(moved.Ok, moved.Error);

        // Three rows, one id: the money leaving, the money arriving, and the charge in its own row.
        // Written as one interpolated string so the id can never land outside the quotes - the gate
        // caught exactly that in my first version, which is what it is for.
        Assert.Equal(3L, Count(t,
            $"SELECT COUNT(*) FROM online_entries WHERE transfer_id = '{moved.Value!.TransferId}';"));

        Assert.Equal(1L, Count(t,
            $"SELECT COUNT(*) FROM online_entries WHERE direction = 'transfer_out'"
            + $" AND tag = 'easypaisa' AND amount_paisa = 60000 AND fee_paisa = 500"
            + $" AND transfer_id = '{moved.Value.TransferId}';"));

        Assert.Equal(1L, Count(t,
            $"SELECT COUNT(*) FROM online_entries WHERE direction = 'transfer_in'"
            + $" AND tag = 'jazzcash' AND amount_paisa = 60000 AND fee_paisa = 0"
            + $" AND transfer_id = '{moved.Value.TransferId}';"));

        Assert.Equal(1L, Count(t,
            $"SELECT COUNT(*) FROM online_entries WHERE direction = 'fee'"
            + $" AND tag = 'easypaisa' AND amount_paisa = 500"
            + $" AND transfer_id = '{moved.Value.TransferId}';"));

        // The balances the move left: 1000 - 600 - 5 = 395, and JazzCash holds exactly the 600 that
        // arrived - never 595, because the fee did not come out of the money that moved.
        Assert.Equal(39500L, Balance(t, OnlineLedgerService.Easypaisa));
        Assert.Equal(60000L, Balance(t, OnlineLedgerService.JazzCash));
        Assert.Equal(39500L, moved.Value.FromBalanceAfterPaisa);
        Assert.Equal(60000L, moved.Value.ToBalanceAfterPaisa);
    }

    [Fact]
    public void TheFeeIsItsOwnRowAndIsNotCountedTwice()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);

        Assert.True(Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 50000,
            FeePaisa = 700
        }).Ok);

        // If the parent's `fee_paisa` were subtracted as well as the fee row, the wallet would read
        // 1000 - 500 - 7 - 7 = 486. It must read 493: the charge once, through its own row.
        Assert.Equal(49300L, Balance(t, OnlineLedgerService.Easypaisa));

        // The shop's online money as a whole: 1000 in, 7 out as a charge, the 500 still ours in the
        // other wallet. Nothing was created or lost by moving it.
        Assert.Equal(99300L,
            Balance(t, OnlineLedgerService.Easypaisa) + Balance(t, OnlineLedgerService.JazzCash));
    }

    // ---------------------------------------------------------------- the refusals

    [Fact]
    public void AMoveBiggerThanTheWalletIsRefusedAndNothingIsWritten()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 10000);    // Rs 100

        var moved = Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 100000,
            FeePaisa = 0
        });

        Assert.False(moved.Ok);

        // Named, not silent: the sentence says how much is actually there.
        Assert.Contains("Rs 100", moved.Error!);
        Assert.Contains("easypaisa", moved.Error!);

        // Not one half of it was written, and the empty wallet did not arrive anywhere.
        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM online_entries;"));
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM online_entries WHERE direction = 'transfer_in';"));
        Assert.Equal(10000L, Balance(t, OnlineLedgerService.Easypaisa));
    }

    [Fact]
    public void TheFeeIsCountedAgainstTheWalletToo()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 10000);    // exactly Rs 100

        // Moving the whole 100 leaves nothing for the 5 rupee charge, so the request ends at -5.
        // The refusal must be about the fee as well, or the wallet would go below zero.
        var withFee = Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 10000,
            FeePaisa = 500
        });

        Assert.False(withFee.Ok);
        Assert.Contains("Rs 5", withFee.Error!);
        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM online_entries;"));

        // Without the fee the same move is fine, which proves the refusal was the charge and not the money.
        Assert.True(Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 10000
        }).Ok);
        Assert.Equal(0L, Balance(t, OnlineLedgerService.Easypaisa));
        Assert.Equal(10000L, Balance(t, OnlineLedgerService.JazzCash));
    }

    [Fact]
    public void AWallettCannotMoveMoneyIntoItself()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);

        var same = Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.Easypaisa,
            AmountPaisa = 10000
        });

        Assert.False(same.Ok);
        Assert.Contains("two different wallets", same.Error!);

        // Two lines in one wallet would have cancelled out to zero and looked like a move. Nothing
        // was written at all.
        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM online_entries;"));
    }

    [Fact]
    public void AMoveOfNothingOrANegativeFeeIsRefusedByName()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);

        var zero = Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa, ToTag = OnlineLedgerService.JazzCash, AmountPaisa = 0
        });
        Assert.False(zero.Ok);
        Assert.Contains("records nothing", zero.Error!);

        var negativeFee = Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa, ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 10000, FeePaisa = -1
        });
        Assert.False(negativeFee.Ok);
        Assert.Contains("cannot be negative", negativeFee.Error!);

        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM online_entries;"));
    }

    // ---------------------------------------------------------------- the preview

    [Fact]
    public void AReviewedTransferIsRefusedWhenItsDrawerClosesBeforeConfirmation()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        var shifts = TestData.Shifts(t);
        var opened = shifts.Open(TestData.Owner, 0, "reviewed transfer fixture");
        Assert.True(opened.Ok, opened.Error);

        var reviewed = new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 30000,
            ShiftId = opened.Value!.Id
        };
        Assert.True(shifts.Close(TestData.Owner, 0, null).Ok);

        var moved = Book(t).Move(TestData.Owner, reviewed);

        Assert.False(moved.Ok);
        Assert.Contains("drawer changed", moved.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(100000L, Balance(t, OnlineLedgerService.Easypaisa));
        Assert.Equal(0L, Count(t,
            "SELECT COUNT(*) FROM online_entries WHERE direction IN ('transfer_in', 'transfer_out');"));
    }

    [Fact]
    public void ThePreviewShowsBothBalancesAndWritesNothing()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);

        var preview = Book(t).Preview(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 40000,
            FeePaisa = 200
        });

        Assert.True(preview.Ok, preview.Error);
        Assert.Equal(59800L, preview.Value!.FromBalanceAfterPaisa);
        Assert.Equal(40000L, preview.Value.ToBalanceAfterPaisa);

        // A preview is a question, never a write.
        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM online_entries;"));
        Assert.Equal(100000L, Balance(t, OnlineLedgerService.Easypaisa));

        // And it refuses where the write would refuse, with the same sentence.
        var tooBig = Book(t).Preview(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa, ToTag = OnlineLedgerService.JazzCash, AmountPaisa = 500000
        });
        Assert.False(tooBig.Ok);
        // Money.Format groups thousands: Rs 1,000, not Rs 1000. (This is the fourth time this
        // file's arithmetic has been read back to me by CI - the number is right, the printing
        // is what I keep mis-remembering.)
        Assert.Contains("Rs 1,000", tooBig.Error!);
    }

    // ---------------------------------------------------------------- one id, once

    [Fact]
    public void TheSameRequestIdMovesTheMoneyOnce()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        var identity = new OperationIdentityService(t.Database, t.Audit, t.Log);
        var book = Book(t, identity);

        var move = new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 30000
        };

        var first = book.Move(TestData.Owner, move, "op-transfer-once");
        Assert.True(first.Ok, first.Error);

        var again = book.Move(TestData.Owner, move, "op-transfer-once");
        Assert.True(again.Ok, again.Error);

        // The retry is the SAME move: same id, and the book holds it once. THREE rows, not two:
        // the opening, and the move's own two halves - the retry added nothing. (My first version
        // counted two and forgot the opening row; the arithmetic named the line.)
        Assert.Equal(first.Value!.TransferId, again.Value!.TransferId);
        Assert.Equal(3L, Count(t, "SELECT COUNT(*) FROM online_entries;"));
        Assert.Equal(70000L, Balance(t, OnlineLedgerService.Easypaisa));
        Assert.Equal(30000L, Balance(t, OnlineLedgerService.JazzCash));
    }

    // ---------------------------------------------------------------- no half move

    [Fact]
    public void AFailedArrivalLeavesNoDeparture()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);

        // A fault on the array side only: the arrival's row cannot be written, after the departure
        // has already been written in the same transaction. If the move were two transactions, the
        // money would be gone from Easypaisa and absent from JazzCash.
        t.Database.Tx(c =>
        {
            t.Database.Execute(c, "CREATE TRIGGER synthetic_transfer_arrival_fault "
                + "BEFORE INSERT ON online_entries WHEN NEW.direction = 'transfer_in' "
                + "BEGIN SELECT RAISE(ABORT, 'synthetic-arrival-fault'); END;");
        });

        var moved = Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 40000,
            FeePaisa = 100
        });

        Assert.False(moved.Ok);

        // The owner is told that nothing moved - and it is true, which is the whole point of this
        // test. The sentence is the generic one, not the arrival's, because the trigger's exception
        // reaches the outer handler rather than coming back as a refused Write: what matters is that
        // the shop is told the truth (nothing was written), never which layer noticed.
        Assert.Contains("Nothing was moved", moved.Error!);

        // Not the departure, not the fee, not the arrival.
        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM online_entries;"));
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM online_entries WHERE direction = 'transfer_out';"));
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM online_entries WHERE direction = 'fee';"));
        Assert.Equal(100000L, Balance(t, OnlineLedgerService.Easypaisa));
        Assert.Equal(0L, Balance(t, OnlineLedgerService.JazzCash));

        // And the same move goes through once the fault is gone, which proves the refusal was the
        // fault and not the money.
        t.Database.Tx(c => t.Database.Execute(c, "DROP TRIGGER synthetic_transfer_arrival_fault;"));
        Assert.True(Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 40000,
            FeePaisa = 100
        }).Ok);
        Assert.Equal(59900L, Balance(t, OnlineLedgerService.Easypaisa));
        Assert.Equal(40000L, Balance(t, OnlineLedgerService.JazzCash));
    }

    // ---------------------------------------------------------------- the audit trail

    [Fact]
    public void TheMoveIsInTheAuditTrailWithBothWallets()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);

        Assert.True(Book(t).Move(TestData.Owner, new OnlineTransferService.TransferInput
        {
            FromTag = OnlineLedgerService.Easypaisa,
            ToTag = OnlineLedgerService.JazzCash,
            AmountPaisa = 20000,
            FeePaisa = 300,
            Note = "monthly float"
        }).Ok);

        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM audit_logs WHERE action = 'online_transfer';"));

        var detail = t.Database.Query<string>(t.Database.Open(),
            "SELECT IFNULL(new_value, '') FROM audit_logs WHERE action = 'online_transfer';").Single();

        Assert.Contains("easypaisa -> jazzcash", detail);
        Assert.Contains("Rs 200", detail);
        Assert.Contains("Rs 3", detail);
    }
}
