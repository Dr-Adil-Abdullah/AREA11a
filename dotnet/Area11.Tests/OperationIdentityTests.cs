using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Portion 3 (حصہ ۳) — durable identity foundations. A write that never reached a verified
/// outcome must never be silently repeated: the identity is durable, the shop is bound to it,
/// the content is bound to it, the result is stored with it, and an interrupted request waits
/// for the owner's verification.
/// </summary>
public sealed class OperationIdentityTests
{
    private static (TestDatabase Test, User Owner) Owner(out OperationIdentityService identity)
    {
        var test = new TestDatabase();
        var login = new AuthService(test.Database, test.Audit, test.Settings, test.Log)
            .Login("admin", "area11");
        Assert.True(login.Ok, login.Error);
        identity = new OperationIdentityService(test.Database, test.Audit, test.Log);
        return (test, login.Value!);
    }

    private static ProductService Products(TestDatabase test, OperationIdentityService identity) =>
        new(test.Database, test.Audit, test.Log, identity: identity);

    private static ProductPatch Tablet(string name = "Aspirin 500mg") => new()
    {
        Name = name,
        RetailPaisa = 1200,
        CostPaisa = 800
    };

    private static long TableCount(TestDatabase test)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM sqlite_master WHERE type = 'table' AND name = 'operation_identity';") ?? 0L);
    }

    private static (string Status, string? ResultJson) Row(TestDatabase test, string operationId)
    {
        using var connection = test.Database.Open();
        var row = test.Database.QuerySingle<OperationIdentity>(connection,
            "SELECT operation_id AS OperationId, shop_key AS ShopKey, operation AS Operation, " +
            "content_hash AS ContentHash, status AS Status, result_json AS ResultJson, " +
            "note AS Note, created_at AS CreatedAt, finished_at AS FinishedAt " +
            "FROM operation_identity WHERE operation_id = @id;", new { id = operationId });

        Assert.NotNull(row);
        return (row.Status, row.ResultJson);
    }

    private static long ProductCount(TestDatabase test)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, "SELECT COUNT(1) FROM products;") ?? 0L);
    }

    [Fact]
    public void TheMigrationCreatesTheTable()
    {
        var (test, _) = Owner(out _);
        using (test)
        {
            Assert.Equal(1, TableCount(test));
        }
    }

    [Fact]
    public void CreateWithout_Identity_IsTheUnchangedLegacyPath()
    {
        var (test, owner) = Owner(out var identity);
        using (test)
        {
            var products = Products(test, identity);

            Assert.True(products.Create(owner, Tablet()).Ok);
            Assert.True(products.Create(owner, Tablet("Other tablet")).Ok);
            Assert.Equal(2, ProductCount(test));
        }
    }

    [Fact]
    public void RetryingTheSameIdentity_ReturnsTheFirstResult_WithoutRepeatingTheWrite()
    {
        var (test, owner) = Owner(out var identity);
        using (test)
        {
            var products = Products(test, identity);

            var first = products.Create(owner, Tablet(), operationId: "op-same-1");
            var second = products.Create(owner, Tablet(), operationId: "op-same-1");

            Assert.True(first.Ok, first.Error);
            Assert.True(second.Ok, second.Error);
            Assert.Equal(first.Value, second.Value);
            Assert.Equal(1, ProductCount(test));
            Assert.Contains(second.Warnings, warning => warning.Contains("not repeated", StringComparison.Ordinal));
            Assert.Equal("committed", Row(test, "op-same-1").Status);
        }
    }

    [Fact]
    public void TheSameIdentityWithDifferentDetails_IsRefused_AndWritesNothing()
    {
        var (test, owner) = Owner(out var identity);
        using (test)
        {
            var products = Products(test, identity);

            Assert.True(products.Create(owner, Tablet(), operationId: "op-different-1").Ok);

            var changed = Tablet();
            changed.RetailPaisa = 9900;
            var refused = products.Create(owner, changed, operationId: "op-different-1");

            Assert.False(refused.Ok);
            Assert.Equal(1, ProductCount(test));
            Assert.Equal("committed", Row(test, "op-different-1").Status);
        }
    }

    [Fact]
    public void AnInterruptedRequest_NeedsTheOwnersVerification_AbsentMeansRetryIsSafe()
    {
        var (test, owner) = Owner(out var identity);
        using (test)
        {
            // Tx A is the only part of the request that survived the simulated app stop.
            var begun = identity.BeginComposed("op-interrupted-1", OperationIdentityService.OperationProductCreate,
                "{\"name\":\"Aspirin 500mg\"}", "Aspirin 500mg");
            Assert.Equal(OperationIdentityBeginKind.Proceed, begun.Kind);

            Assert.Equal(1, identity.MarkInterrupted());

            // Nobody may retry while the request is unverified.
            var retry = identity.BeginComposed("op-interrupted-1", OperationIdentityService.OperationProductCreate,
                "{\"name\":\"Aspirin 500mg\"}", "Aspirin 500mg");
            Assert.Equal(OperationIdentityBeginKind.VerificationRequired, retry.Kind);

            var refused = Products(test, identity).Create(owner, Tablet(), operationId: "op-interrupted-1");
            Assert.False(refused.Ok);
            Assert.True(refused.NoCommitConfirmed);
            Assert.Equal(0, ProductCount(test));

            // Owner verified absent: the retry is safe and is allowed again.
            Assert.True(identity.ResolveVerified(owner, "op-interrupted-1", present: false).Ok);
            var retried = Products(test, identity).Create(owner, Tablet(), operationId: "op-interrupted-1");
            Assert.True(retried.Ok, retried.Error);
            Assert.Equal(1, ProductCount(test));
            Assert.Equal("committed", Row(test, "op-interrupted-1").Status);
        }
    }

    [Fact]
    public void VerifiedPresent_ClosesTheInterruptedRequestForever()
    {
        var (test, owner) = Owner(out var identity);
        using (test)
        {
            Assert.Equal(OperationIdentityBeginKind.Proceed,
                identity.BeginComposed("op-interrupted-2", OperationIdentityService.OperationProductCreate,
                    "{\"name\":\"Asp\"}", "Asp").Kind);
            Assert.Equal(1, identity.MarkInterrupted());

            Assert.True(identity.ResolveVerified(owner, "op-interrupted-2", present: true).Ok);

            var same = identity.BeginComposed("op-interrupted-2", OperationIdentityService.OperationProductCreate,
                "{\"name\":\"Asp\"}", "Asp");
            Assert.Equal(OperationIdentityBeginKind.ResolvedAlready, same.Kind);

            var refused = Products(test, identity).Create(owner, Tablet(), operationId: "op-interrupted-2");
            Assert.False(refused.Ok);
            Assert.Equal(0, ProductCount(test));
        }
    }

    [Fact]
    public void AConfirmedRollback_MarksTheIdentityFailed_AndAFixedRetryMayProceed()
    {
        var (test, owner) = Owner(out var identity);
        using (test)
        {
            var products = Products(test, identity);
            var first = Tablet();
            first.Barcode = "123456";
            Assert.True(products.Create(owner, first, operationId: "op-dup-1").Ok);

            // Same barcode: the business write rolls back, the identity must close as failed.
            var clashing = Tablet("Other tablet");
            clashing.Barcode = "123456";
            var clash = products.Create(owner, clashing, operationId: "op-dup-2");
            Assert.False(clash.Ok);
            Assert.Equal("failed", Row(test, "op-dup-2").Status);
            Assert.Equal(1, ProductCount(test));

            // The operator fixes the barcode; the retry with the changed details is allowed.
            var fixedPatch = Tablet("Other tablet");
            fixedPatch.Barcode = "654321";
            var retried = products.Create(owner, fixedPatch, operationId: "op-dup-2");
            Assert.True(retried.Ok, retried.Error);
            Assert.Equal("committed", Row(test, "op-dup-2").Status);
            Assert.Equal(2, ProductCount(test));
        }
    }

    [Fact]
    public void TheShopKey_IsGeneratedOnce_AndKeptAcrossSessions()
    {
        var (test, _) = Owner(out var identity);
        using (test)
        {
            using (var connection = test.Database.Open())
            {
                var generated = identity.EnsureShopKey(connection);
                Assert.False(string.IsNullOrWhiteSpace(generated));
                Assert.Equal(generated, identity.EnsureShopKey(connection));
            }

            // A new service instance over the same shop must find the same identity.
            var second = new OperationIdentityService(test.Database, test.Audit, test.Log);
            using (var verifyConnection = test.Database.Open())
            {
                var again = Convert.ToString(test.Database.Scalar(verifyConnection,
                    "SELECT value FROM settings WHERE key = @key;", new { key = OperationIdentityService.ShopKeyName }));
                Assert.False(string.IsNullOrWhiteSpace(again));
                Assert.Equal(again, second.EnsureShopKey(verifyConnection));
            }
        }
    }

    [Fact]
    public void TheStartupSweep_ReportsNoInterruptions_WhenNothingWasInFlight()
    {
        var (test, owner) = Owner(out var identity);
        using (test)
        {
            var products = Products(test, identity);
            Assert.True(products.Create(owner, Tablet(), operationId: "op-clean-1").Ok);

            Assert.Equal(0, identity.MarkInterrupted());
            Assert.Empty(identity.Unresolved());
        }
    }

    [Fact]
    public void ACashier_CannotVerifyAnInterruptedOperation()
    {
        var (test, _) = Owner(out var identity);
        using (test)
        {
            Assert.Equal(OperationIdentityBeginKind.Proceed,
                identity.BeginComposed("op-cashier-1", OperationIdentityService.OperationProductCreate,
                    "{\"name\":\"x\"}", "x").Kind);
            Assert.Equal(1, identity.MarkInterrupted());

            var cashier = new User { Id = 99, Name = "Bilal", Role = "cashier", Active = true };
            Assert.False(identity.ResolveVerified(cashier, "op-cashier-1", present: false).Ok);
            Assert.Equal("unknown", Row(test, "op-cashier-1").Status);
        }
    }

    [Fact]
    public void Verification_IsAudited_NeverWithContent()
    {
        var (test, owner) = Owner(out var identity);
        using (test)
        {
            Assert.Equal(OperationIdentityBeginKind.Proceed,
                identity.BeginComposed("op-audit-1", OperationIdentityService.OperationProductCreate,
                    "{\"name\":\"SecretContent\"}", "SecretContent").Kind);
            Assert.Equal(1, identity.MarkInterrupted());

            Assert.True(identity.ResolveVerified(owner, "op-audit-1", present: false).Ok);

            using var connection = test.Database.Open();
            var audit = Convert.ToString(test.Database.Scalar(connection,
                "SELECT COALESCE(GROUP_CONCAT(details, '|'), '') FROM audit_logs WHERE action = 'operation_identity_verify';"));
            Assert.NotNull(audit);
            Assert.Contains("absent", audit!, StringComparison.Ordinal);
            Assert.DoesNotContain("SecretContent", audit, StringComparison.OrdinalIgnoreCase);

            Assert.Equal("کیا Safe کی تصدیق شدہ ابتدائی گنتی ریکارڈ میں درج ہے؟",
                OperationIdentityService.VerificationQuestion(OperationIdentityService.OperationSafeOpeningCreate));
            Assert.Equal("کیا Safe کی یہ گنتی ریکارڈ میں درج ہے؟",
                OperationIdentityService.VerificationQuestion(OperationIdentityService.OperationSafeVarianceCount));
            Assert.Equal("کیا Owner کا Safe variance پر فیصلہ ریکارڈ میں درج ہے؟",
                OperationIdentityService.VerificationQuestion(OperationIdentityService.OperationSafeVarianceResolve));
            Assert.Equal("کیا یہ cash movement drawer اور Safe ledger میں درج ہے؟",
                OperationIdentityService.VerificationQuestion(OperationIdentityService.OperationCashMovementCreate));
        }
    }

    [Fact]
    public void TheContentHash_IsStableForTheSameDetails_AndDifferentForChangedDetails()
    {
        var first = OperationIdentityService.ComputeHash("{\"a\":1}");

        Assert.Equal(first, OperationIdentityService.ComputeHash("{\"a\":1}"));
        Assert.NotEqual(first, OperationIdentityService.ComputeHash("{\"a\":2}"));
        Assert.All(first, ch => Assert.True(char.IsAsciiHexDigit(ch)));
    }
}
