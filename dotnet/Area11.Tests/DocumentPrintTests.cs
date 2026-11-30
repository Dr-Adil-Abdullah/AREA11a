using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Synthetic page-handoff tests. Never opens Windows dialogs, files or a printer queue.</summary>
public sealed class DocumentPrintTests
{
    private static ReceiptDocument Paper(string title = "Fresh bill") => new()
    {
        Title = title,
        Lines = new() { new("اردو نام"), new("Selected-period detail", ReceiptAlign.Center, bold: true) }
    };
    private static ServiceResult<IReadOnlyList<ReceiptDocument>> Ready() =>
        ServiceResult<IReadOnlyList<ReceiptDocument>>.Success(new[] { Paper() });

    [Fact]
    public void DialogThenFreshAuthorizationThenReadThenFinalAuthorizationThenSubmit()
    {
        var order = new List<string>();
        var result = DocumentPrintService.Print(() => { order.Add("dialog"); return true; },
            () => { order.Add("authorize"); return true; },
            () => { order.Add("read"); return Ready(); }, _ => order.Add("submit"));
        Assert.True(result.Ok);
        Assert.Equal(new[] { "authorize", "dialog", "authorize", "read", "authorize", "submit" }, order);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public void CancelNeverReadsDataOrSubmits(bool? accepted)
    {
        var reads = 0; var submits = 0;
        var result = DocumentPrintService.Print(() => accepted, () => true,
            () => { reads++; return Ready(); }, _ => submits++);
        Assert.False(result.Ok); Assert.Contains("Cancelled", result.Error);
        Assert.Equal(0, reads); Assert.Equal(0, submits);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AnyFailedAuthorizationStopsSubmission(int failAt)
    {
        var checks = 0; var submits = 0;
        var result = DocumentPrintService.Print(() => true, () => ++checks != failAt, Ready, _ => submits++);
        Assert.False(result.Ok); Assert.Equal(failAt, checks); Assert.Equal(0, submits);
    }

    [Theory]
    [InlineData("dialog")]
    [InlineData("authorize")]
    [InlineData("read")]
    [InlineData("submit")]
    public void ExceptionsAreContainedWithoutRawPrinterFallbackOrPrivateDetail(string stage)
    {
        var submitted = 0;
        var result = DocumentPrintService.Print(() => stage == "dialog" ? throw new Exception("private") : true,
            () => stage == "authorize" ? throw new Exception("private") : true,
            () => stage == "read" ? throw new Exception("private") : Ready(),
            _ => { submitted++; if (stage == "submit") throw new Exception("private"); });
        Assert.False(result.Ok); Assert.DoesNotContain("private", result.Error);
        Assert.Contains("Check the selected queue", result.Error);
        Assert.Equal(stage == "submit" ? 1 : 0, submitted);
    }

    [Fact]
    public void FailedFreshReadNeverUsesEarlierPreview()
    {
        var calls = 0;
        var result = DocumentPrintService.Print(() => true, () => true,
            () => ServiceResult<IReadOnlyList<ReceiptDocument>>.Fail("Permission revoked"), _ => calls++);
        Assert.False(result.Ok); Assert.Equal("Permission revoked", result.Error); Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyCollectionOrEmptyDocumentNeverReachesPrinter(bool emptyDocument)
    {
        var calls = 0;
        IReadOnlyList<ReceiptDocument> documents = emptyDocument ? new[] { new ReceiptDocument() } : Array.Empty<ReceiptDocument>();
        var result = DocumentPrintService.Print(() => true, () => true,
            () => ServiceResult<IReadOnlyList<ReceiptDocument>>.Success(documents), _ => calls++);
        Assert.False(result.Ok); Assert.Equal(0, calls);
    }

    [Fact]
    public void FreshBuilderRunsOnlyAfterModalSelectionAndRebuildsEveryAttempt()
    {
        var value = "before"; var received = new List<string>();
        ServiceResult Run() => DocumentPrintService.Print(() => { value = "after"; return true; }, () => true,
            () => ServiceResult<IReadOnlyList<ReceiptDocument>>.Success(new[] { Paper(value) }),
            documents => received.Add(Assert.Single(documents).Title));
        Assert.True(Run().Ok); value = "old preview"; Assert.True(Run().Ok);
        Assert.Equal(new[] { "after", "after" }, received);
    }

    [Fact]
    public void PaperTextAlignmentAndUnicodeAreNotConvertedToRawOrPdfAscii()
    {
        var original = Paper(); ReceiptDocument? submitted = null;
        var result = DocumentPrintService.Print(() => true, () => true,
            () => ServiceResult<IReadOnlyList<ReceiptDocument>>.Success(new[] { original }),
            documents => submitted = Assert.Single(documents));
        Assert.True(result.Ok); Assert.Same(original, submitted);
        Assert.Equal("اردو نام", submitted!.Lines[0].Text);
        Assert.Equal(ReceiptAlign.Center, submitted.Lines[1].Align); Assert.True(submitted.Lines[1].Bold);
    }

    [Fact]
    public void SummarySelectionNeverAddsFullReceipts()
    {
        var job = new BulkPrintJob { Summary = Paper("summary"), Documents = new() { Paper("bill1"), Paper("bill2") } };
        var result = DocumentPrintService.Select(job, summary: true);
        Assert.True(result.Ok); Assert.Same(job.Summary, Assert.Single(result.Value!));
    }

    [Fact]
    public void FullSelectionNeverAddsSummaryAndPreservesOrder()
    {
        var job = new BulkPrintJob { Summary = Paper("summary"), Documents = new() { Paper("bill1"), Paper("bill2") } };
        var result = DocumentPrintService.Select(job, summary: false);
        Assert.True(result.Ok); Assert.Equal(new[] { "bill1", "bill2" }, result.Value!.Select(d => d.Title));
        Assert.Equal(2, job.Documents.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyBulkIsRefusedForBothShapes(bool summary)
    {
        Assert.False(DocumentPrintService.Select(new BulkPrintJob { Summary = Paper() }, summary).Ok);
    }

    [Fact]
    public void MissingSummaryIsNotReplacedWithUnrequestedDetails()
    {
        var result = DocumentPrintService.Select(new BulkPrintJob { Documents = new() { Paper() } }, summary: true);
        Assert.False(result.Ok); Assert.Contains("summary is missing", result.Error);
    }

    [Fact]
    public void RawServiceRefusesA4BeforeAnyOperatingSystemOrSpoolerCall()
    {
        using var t = new TestDatabase();
        t.Database.Tx(c => t.Database.Execute(c, "UPDATE settings SET value='\"a4_list\"' WHERE key='printer.bulkFormat';"));
        t.Settings.Reload();
        Assert.Equal("a4_list", t.Settings.GetString("printer.bulkFormat"));
        var result = new PrinterService(t.Settings, t.Log).PrintBulk(new BulkPrintJob
        {
            Summary = Paper(), Documents = new() { Paper() }
        });
        Assert.False(result.Ok); Assert.Contains("Windows document printer", result.Error);
    }

    [Fact]
    public void RealEnabledSessionRevokedWhileDialogOpenStopsBeforeDataRead()
    {
        using var t = new TestDatabase(); t.Database.Sessions.Enable();
        var auth = new AuthService(t.Database, t.Audit, t.Settings, t.Log);
        var login = auth.Login("admin", "area11"); Assert.True(login.Ok, login.Error);
        var user = Assert.IsType<User>(login.Value); var reads = 0; var submits = 0;
        var result = DocumentPrintService.Print(() => { t.Database.Sessions.Revoke(user); return true; },
            () => auth.CheckSession(user).Ok, () => { reads++; return Ready(); }, _ => submits++);
        Assert.False(result.Ok); Assert.Equal(0, reads); Assert.Equal(0, submits);
    }

    [Fact]
    public void CurrentModuleDenialDuringDialogIsNotOverriddenByValidSessionOrOldPreview()
    {
        using var t = new TestDatabase(); var user = TestData.AddUser(t, "salesman");
        var access = new ProductHistoryAccessService(t.Database, TestData.Permissions(t), t.Settings);
        Assert.True(access.Read(user).Ok); var submits = 0;
        var result = DocumentPrintService.Print(() =>
        {
            Assert.True(TestData.Permissions(t).Set(TestData.Owner, user.Id, Modules.Products, false).Ok);
            return true;
        }, () => true, () => access.Read(user).Ok ? Ready()
            : ServiceResult<IReadOnlyList<ReceiptDocument>>.Fail("Current module denied"), _ => submits++);
        Assert.False(result.Ok); Assert.Equal(0, submits);
    }
}
