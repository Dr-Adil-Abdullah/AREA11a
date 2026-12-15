using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using System.IO;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Portion 2 (owner's word): until the factory admin password is changed, every business screen
/// stays closed. These tests pin the rules the gate relies on - the factory word really is the
/// first-start state, the change really persists, the factory word really stops working, and the
/// diagnostics that support reads really cannot carry the shop or its secrets.
/// </summary>
public sealed class DefaultPasswordTests
{
    private static OwnerDefaultPasswordService NewService(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings, test.Log);

    private static AuthService Auth(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings, test.Log);

    private static User Admin(TestDatabase test) =>
        new() { Id = 1, Name = "admin", Role = "owner", Active = true };

    [Fact]
    public void FreshInstall_FactoryWordOpensTheSeat_AndBusinessStaysClosed()
    {
        using var test = new TestDatabase();

        Assert.True(NewService(test).IsFactoryDefault());
        Assert.True(Auth(test).Login("admin", "area11").Ok);
    }

    [Fact]
    public void Change_RejectsAShortPassword()
    {
        using var test = new TestDatabase();

        var result = NewService(test).ChangeOwnFactoryPassword(Admin(test), "abc", "abc");

        Assert.False(result.Ok);
        Assert.True(NewService(test).IsFactoryDefault());
        Assert.True(Auth(test).Login("admin", "area11").Ok);
    }

    [Fact]
    public void Change_RejectsMismatch_AndWritesNothing()
    {
        using var test = new TestDatabase();

        var result = NewService(test).ChangeOwnFactoryPassword(Admin(test), "shop-2026", "shop-2027");

        Assert.False(result.Ok);
        Assert.Equal(0, Audits(test, "secret_change"));
        Assert.True(NewService(test).IsFactoryDefault());
    }

    [Fact]
    public void Change_RefusesTheFactoryWordItself()
    {
        using var test = new TestDatabase();

        var result = NewService(test).ChangeOwnFactoryPassword(Admin(test), "area11", "area11");

        Assert.False(result.Ok);
        Assert.True(NewService(test).IsFactoryDefault());
    }

    [Fact]
    public void Change_Succeeds_FactoryStopsWorking_NewPasswordWorks()
    {
        using var test = new TestDatabase();

        var result = NewService(test).ChangeOwnFactoryPassword(Admin(test), "meridian-rose", "meridian-rose");

        Assert.True(result.Ok, result.Error);
        Assert.False(NewService(test).IsFactoryDefault());
        Assert.False(Auth(test).Login("admin", "area11").Ok);
        Assert.True(Auth(test).Login("admin", "meridian-rose").Ok);
    }

    [Fact]
    public void NonOwnerCannotChangeTheOwnerPassword()
    {
        using var test = new TestDatabase();
        var auth = Auth(test);
        var created = auth.CreateStaff(Admin(test), "Bilal", UserRole.Cashier, "4321");
        Assert.True(created.Ok, created.Error);
        var cashier = new User { Id = created.Value, Name = "Bilal", Role = "cashier", Active = true };

        var result = NewService(test).ChangeOwnFactoryPassword(cashier, "meridian-rose", "meridian-rose");

        Assert.False(result.Ok);
        Assert.Equal(0, Audits(test, "secret_change"));
        Assert.True(NewService(test).IsFactoryDefault());
    }

    [Fact]
    public void ChangePersistsAcrossAFreshServiceInstance_TheRestartCase()
    {
        using var test = new TestDatabase();

        Assert.True(NewService(test).ChangeOwnFactoryPassword(Admin(test), "meridian-rose", "meridian-rose").Ok);

        // A brand-new service instance over the same database is what a restarted app builds.
        Assert.False(NewService(test).IsFactoryDefault());
        Assert.True(Auth(test).Login("admin", "meridian-rose").Ok);
    }

    [Fact]
    public void TheAuditRecordsTheChange_NeverThePassword()
    {
        using var test = new TestDatabase();

        Assert.True(NewService(test).ChangeOwnFactoryPassword(Admin(test), "meridian-rose", "meridian-rose").Ok);
        Assert.Equal(1, Audits(test, "secret_change"));

        using var connection = test.Database.Open();
        var details = Convert.ToString(test.Database.Scalar(connection,
            "SELECT COALESCE(GROUP_CONCAT(details, ' '), '') FROM audit_logs WHERE action = 'secret_change';"));
        Assert.DoesNotContain("meridian-rose", details ?? string.Empty);
    }

    [Fact]
    public void CrashReportText_RedactsUserProfilePathsAndSecretPairs()
    {
        var failure = new Exception(
            @"Could not find file 'C:\Users\adil\Documents\area11.db' while password=area11 was in memory");

        var text = CrashLog.Build("starting the application", failure,
            note: @"called with pin: 9876 from C:\Users\adil\Desktop");

        Assert.DoesNotContain(@"C:\Users\adil", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password=area11", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("pin: 9876", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("C:\\Users\\***", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("password=***", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("pin=***", text, StringComparison.OrdinalIgnoreCase);

        // Ordinary recovery-language prose is never rewritten.
        Assert.Contains("Could not find file", text, StringComparison.Ordinal);
        Assert.Contains("starting the application", text, StringComparison.Ordinal);
    }

    [Fact]
    public void RunTrail_HidesComputerAndAccountName_AndRedactsLinesSentForSupport()
    {
        var folder = Path.Combine(Path.GetTempPath(), "area11-portion2-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "last-run.txt");

        Assert.Equal(file, RunTrail.Begin("v0.167.0 (Verbena)", file));
        RunTrail.Step(@"opened C:\Users\adil\Documents\area11.db with password=area11", file);

        var text = File.ReadAllText(file);
        Assert.Contains("Computer: hidden", text, StringComparison.Ordinal);
        Assert.Contains("Windows : hidden", text, StringComparison.Ordinal);
        Assert.DoesNotContain(@"C:\Users\adil", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password=area11", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("password=***", text, StringComparison.OrdinalIgnoreCase);

        try { Directory.Delete(folder, recursive: true); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { /* %TEMP% sweeps it */ }
    }

    [Fact]
    public void AFailedWrite_FailsClosed_AndNothingIsHalfWritten()
    {
        using var test = new TestDatabase();

        // Break the write path on purpose: the business table is renamed away for one call.
        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection, "ALTER TABLE users RENAME TO users_broken;");
        }

        var result = NewService(test).ChangeOwnFactoryPassword(Admin(test), "meridian-rose", "meridian-rose");

        Assert.False(result.Ok);
        Assert.Equal(0, Audits(test, "secret_change"));

        using (var restore = test.Database.Open())
        {
            test.Database.Execute(restore, "ALTER TABLE users_broken RENAME TO users;");
        }

        // Whatever happened inside, the factory password still signs in - no partial change survived.
        Assert.True(Auth(test).Login("admin", "area11").Ok);
        Assert.False(Auth(test).Login("admin", "meridian-rose").Ok);
    }

    [Theory]
    [InlineData(@"path C:\Users\owner\file.txt", @"C:\Users\***")]
    [InlineData(@"path C:\\Users\\owner\\file.txt", @"C:\\Users\\***")]
    [InlineData("word password=swordfish here", "password=***")]
    [InlineData("word token:abc123 here", "token=***")]
    [InlineData("recovery word = opensesame now", "recovery word=***")]
    [InlineData("/home/owner/app", "/home/***")]
    public void LogRedactor_RedactsPathsAndSecretPairs(string input, string expect)
    {
        Assert.Contains(expect, LogRedactor.Redact(input), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("The password is too short.")]
    [InlineData("Signed in: the owner opens the shop")]
    [InlineData("Build v0.167.0 (Verbena)")]
    [InlineData("area11.db")]
    public void LogRedactor_LeavesOrdinaryTextAlone(string input)
    {
        Assert.Equal(input, LogRedactor.Redact(input));
    }

    private static long Audits(TestDatabase test, string action)
    {
        using var connection = test.Database.Open();

        return Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM audit_logs WHERE action = @action;", new { action }) ?? 0L);
    }
}
