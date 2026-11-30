using System.IO;
using System.Text;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public PreparePdf + isolated real files. No shop folders, WhatsApp process or live DB.
/// Fault stores inject boundary failures, not alternative successful persistence algorithms.</summary>
public sealed class PdfExportSafetyTests
{
    private static readonly DateTimeOffset Frozen = new(2026, 11, 10, 12, 34, 56, TimeSpan.Zero);
    private static readonly Guid FixedId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private sealed class PdfFixture : IDisposable
    {
        public TestDatabase Test { get; } = new();
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "area11-pdf-tests", Guid.NewGuid().ToString("N"));
        public string Folder => Path.Combine(Root, "exports");
        public string Logs => Path.Combine(Root, "logs");
        public LogService Log { get; }
        public PdfFixture()
        {
            Directory.CreateDirectory(Folder);
            Log = new LogService(Logs);
            var saved = Test.Settings.Set(MasterFoundationSettings.WhatsAppExportDirectory, Folder, TestData.Owner);
            Assert.True(saved.Ok, saved.Error);
        }
        public WhatsAppService Service(PdfExportFileStore? store = null) => new(Test.Settings, Log, store);
        public string[] Files() => Directory.GetFiles(Folder);
        public void Dispose()
        {
            Test.Dispose();
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
        }
    }

    private sealed class FaultStore : PdfExportFileStore
    {
        public DateTimeOffset Now { get; set; } = Frozen;
        public Func<Guid>? Id { get; init; }
        public string Fault { get; init; } = string.Empty;
        public bool FailCleanup { get; init; }
        public Action<string>? BeforeCreate { get; init; }
        public Action<string>? BeforePublish { get; init; }
        public int Creates;
        public int Publishes;
        public int Deletes;
        public string? Pending { get; private set; }
        public override DateTimeOffset UtcNow => Now;
        public override Guid NewId() => Id?.Invoke() ?? base.NewId();
        public override void CreateDirectory(string folder)
        {
            if (Fault == "folder-permission") throw new UnauthorizedAccessException("synthetic folder denied");
            base.CreateDirectory(folder);
        }
        public override Stream CreateNew(string path)
        {
            Interlocked.Increment(ref Creates); Pending = path;
            BeforeCreate?.Invoke(path);
            if (Fault == "create-permission") throw new UnauthorizedAccessException("synthetic create denied");
            if (Fault == "create-io") throw new IOException("synthetic disk full");
            var output = base.CreateNew(path);
            return Fault is "write" or "close" ? new FaultStream(output, Fault) : output;
        }
        public override void Flush(Stream output)
        {
            if (Fault == "flush") throw new IOException("synthetic flush failure");
            // An existence-like error during Flush must NOT trigger a new-name retry.
            if (Fault == "flush-collision-code") throw new IOException("synthetic flush failure", unchecked((int)0x80070050));
            base.Flush(output);
        }
        public override void Publish(string pendingPath, string path)
        {
            Interlocked.Increment(ref Publishes);
            BeforePublish?.Invoke(path);
            if (Fault == "publish-permission") throw new UnauthorizedAccessException("synthetic rename denied");
            if (Fault == "publish-io") throw new IOException("synthetic rename failure");
            base.Publish(pendingPath, path);
        }
        public override void Delete(string ownedPendingPath)
        {
            Interlocked.Increment(ref Deletes);
            if (FailCleanup) throw new IOException("synthetic cleanup failure");
            base.Delete(ownedPendingPath);
        }
    }

    private sealed class FaultStream : Stream
    {
        private readonly Stream _inner;
        private readonly string _fault;
        public FaultStream(Stream inner, string fault) { _inner = inner; _fault = fault; }
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _inner.Length;
        public override long Position { get => _inner.Position; set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => _inner.SetLength(value);
        public override void Flush() => _inner.Flush();
        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_fault == "write")
            {
                _inner.Write(buffer, offset, Math.Min(7, count));
                throw new IOException("synthetic disk full during write");
            }
            _inner.Write(buffer, offset, count);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) _inner.Dispose();
            base.Dispose(disposing);
            if (disposing && _fault == "close") throw new IOException("synthetic close failure");
        }
    }

    [Fact]
    public void NameHasInvariantUtcTimeAndRandomSuffixAndFileIsComplete()
    {
        using var f = new PdfFixture();
        var result = f.Service(new FaultStore()).PreparePdf("Bill", new[] { "payload" }, "invoice.pdf");
        Assert.True(result.Ok, result.Error);
        Assert.Matches(@"^invoice_20261110_123456_0000000Z_[0-9a-f]{32}\.pdf$", Path.GetFileName(result.Value!));
        Assert.Equal(f.Folder, Path.GetDirectoryName(result.Value!));
        Assert.Equal(PdfWriter.Write("Bill", new[] { "payload" }), File.ReadAllBytes(result.Value!));
        Assert.Single(f.Files());
        Assert.Empty(Directory.GetFiles(f.Folder, "*.partial"));
    }

    [Fact]
    public void RepeatedRequestNeverChangesTheLegacyOrEarlierExport()
    {
        using var f = new PdfFixture();
        var legacy = Path.Combine(f.Folder, "bill.pdf"); File.WriteAllText(legacy, "old bill sentinel");
        var service = f.Service(new FaultStore());
        var first = service.PreparePdf("Bill", new[] { "first" }, "bill.pdf");
        Assert.True(first.Ok, first.Error); var bytes = File.ReadAllBytes(first.Value!);
        var second = service.PreparePdf("Bill", new[] { "second" }, "bill.pdf");
        Assert.True(second.Ok, second.Error); Assert.NotEqual(first.Value, second.Value);
        Assert.Equal(bytes, File.ReadAllBytes(first.Value!));
        Assert.Equal("old bill sentinel", File.ReadAllText(legacy)); Assert.Equal(3, f.Files().Length);
    }

    [Fact]
    public void ClockRollbackDoesNotReuseAnEarlierExport()
    {
        using var f = new PdfFixture(); var store = new FaultStore(); var service = f.Service(store);
        var first = service.PreparePdf("Bill", new[] { "first" }, "bill.pdf");
        Assert.True(first.Ok, first.Error); var bytes = File.ReadAllBytes(first.Value!);
        store.Now = Frozen.AddYears(-2);
        var second = service.PreparePdf("Bill", new[] { "second" }, "bill.pdf");
        Assert.True(second.Ok, second.Error); Assert.NotEqual(first.Value, second.Value);
        Assert.Contains("20241110_123456", second.Value!);
        Assert.Equal(bytes, File.ReadAllBytes(first.Value!));
    }

    [Fact]
    public async Task SimultaneousRequestsAtOneFrozenTimeHaveDistinctCompleteFiles()
    {
        using var f = new PdfFixture(); var service = f.Service(new FaultStore());
        var results = await Task.WhenAll(Enumerable.Range(0, 32).Select(i => Task.Run(() =>
            (Index: i, Result: service.PreparePdf("Bill", new[] { "request " + i }, "bill.pdf")))));
        foreach (var item in results)
        {
            Assert.True(item.Result.Ok, item.Result.Error);
            Assert.Equal(PdfWriter.Write("Bill", new[] { "request " + item.Index }), File.ReadAllBytes(item.Result.Value!));
        }
        Assert.Equal(32, results.Select(item => item.Result.Value).Distinct().Count());
        Assert.Equal(32, f.Files().Length); Assert.Empty(Directory.GetFiles(f.Folder, "*.partial"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARealExistingCandidateIsPreservedAndANewNameIsRetried(bool finalCollision)
    {
        using var f = new PdfFixture(); var injected = 0; string? oldPath = null;
        Action<string> collide = path =>
        {
            if (Interlocked.Increment(ref injected) == 1) { oldPath = path; File.WriteAllText(path, "collision sentinel"); }
        };
        var store = new FaultStore { BeforeCreate = finalCollision ? null : collide, BeforePublish = finalCollision ? collide : null };
        var result = f.Service(store).PreparePdf("Bill", new[] { "new payload" }, "bill.pdf");
        Assert.True(result.Ok, result.Error); Assert.NotNull(oldPath);
        Assert.Equal("collision sentinel", File.ReadAllText(oldPath!));
        Assert.NotEqual(oldPath, result.Value); Assert.Equal(2, store.Creates);
        Assert.Equal(finalCollision ? 1 : 0, store.Deletes);
        Assert.Equal(PdfWriter.Write("Bill", new[] { "new payload" }), File.ReadAllBytes(result.Value!));
        Assert.Equal(2, f.Files().Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedForcedCollisionIsBoundedAndNeverDeletesTheOldCandidate(bool finalCollision)
    {
        using var f = new PdfFixture(); var store = new FaultStore { Id = () => FixedId };
        var service = f.Service(store);
        var first = service.PreparePdf("Bill", new[] { "first" }, "bill.pdf");
        Assert.True(first.Ok, first.Error); var bytes = File.ReadAllBytes(first.Value!);
        var partial = first.Value! + ".partial";
        if (!finalCollision) File.WriteAllText(partial, "old pending sentinel");
        var second = service.PreparePdf("Bill", new[] { "second" }, "bill.pdf");
        Assert.False(second.Ok); Assert.Null(second.Value); Assert.Contains("eight attempts", second.Error!);
        Assert.Equal(9, store.Creates); Assert.Equal(bytes, File.ReadAllBytes(first.Value!));
        Assert.Equal(finalCollision ? 8 : 0, store.Deletes);
        if (!finalCollision) Assert.Equal("old pending sentinel", File.ReadAllText(partial));
        Assert.Equal(finalCollision ? 1 : 2, f.Files().Length);
    }

    [Theory]
    [InlineData("folder-permission", "permission", 0)]
    [InlineData("create-permission", "permission", 1)]
    [InlineData("create-io", "disk space", 1)]
    [InlineData("write", "disk space", 1)]
    [InlineData("flush", "disk space", 1)]
    [InlineData("flush-collision-code", "disk space", 1)]
    [InlineData("close", "disk space", 1)]
    [InlineData("publish-permission", "permission", 1)]
    [InlineData("publish-io", "disk space", 1)]
    public void BoundaryFailureReturnsClearErrorNoReadyPathAndPreservesOldPdf(string fault, string reason, int creates)
    {
        using var f = new PdfFixture();
        var old = Path.Combine(f.Folder, "bill.pdf"); File.WriteAllText(old, "old pdf sentinel");
        var store = new FaultStore { Fault = fault };
        var result = f.Service(store).PreparePdf("Bill", new[] { "private content not logged" }, "bill.pdf");
        Assert.False(result.Ok); Assert.Null(result.Value);
        Assert.Contains(reason, result.Error!); Assert.Contains("No existing PDF was overwritten", result.Error!);
        Assert.Equal("old pdf sentinel", File.ReadAllText(old)); Assert.Single(f.Files());
        Assert.Equal(creates, store.Creates);
        var logs = string.Join("\n", Directory.GetFiles(f.Logs).Select(File.ReadAllText));
        Assert.Contains("could not be prepared", logs); Assert.DoesNotContain("private content not logged", logs);
    }

    [Fact]
    public void FailedCleanupReportsRetainedPartialAndNeverReturnsItAsReady()
    {
        using var f = new PdfFixture(); var store = new FaultStore { Fault = "write", FailCleanup = true };
        var result = f.Service(store).PreparePdf("Bill", new[] { "payload" }, "bill.pdf");
        Assert.False(result.Ok); Assert.Null(result.Value); Assert.NotNull(store.Pending);
        Assert.Contains(store.Pending!, result.Error!); Assert.Contains("do not attach", result.Error!);
        Assert.True(File.Exists(store.Pending)); Assert.EndsWith(".pdf.partial", Assert.Single(f.Files()));
        Assert.Empty(Directory.GetFiles(f.Folder, "*.pdf")); Assert.Equal(1, store.Deletes);
    }

    [Theory]
    [InlineData("", "bill.pdf")]
    [InlineData("   ", "bill.pdf")]
    [InlineData("Bill", "")]
    [InlineData("Bill", "   ")]
    public void InvalidInputDoesNotTouchTheExportBoundary(string title, string name)
    {
        using var f = new PdfFixture(); var store = new FaultStore();
        var result = f.Service(store).PreparePdf(title, new[] { "payload" }, name);
        Assert.False(result.Ok); Assert.Equal(0, store.Creates); Assert.Empty(f.Files());
    }

    [Fact]
    public void FailedDocumentEnumerationDoesNotCreateAnyFile()
    {
        using var f = new PdfFixture(); var store = new FaultStore();
        var result = f.Service(store).PreparePdf("Bill", BrokenLines(), "bill.pdf");
        Assert.False(result.Ok); Assert.Equal(0, store.Creates); Assert.Empty(f.Files());
    }
    private static IEnumerable<string> BrokenLines()
    {
        yield return "first line";
        throw new IOException("synthetic document read failure");
    }

    [Fact]
    public void ALongSafeStemStillFitsOneWindowsFilenameComponent()
    {
        using var f = new PdfFixture();
        var result = f.Service().PreparePdf("Bill", new[] { "payload" }, new string('x', 300) + ".pdf");
        Assert.True(result.Ok, result.Error);
        Assert.True(Path.GetFileName(result.Value!).Length + ".partial".Length <= 255);
    }

    [Fact]
    public void TimestampUsesUtcEvenWhenClockProvidesAnOffset()
    {
        using var f = new PdfFixture(); var store = new FaultStore { Now = Frozen.ToOffset(TimeSpan.FromHours(5)) };
        var result = f.Service(store).PreparePdf("Bill", new[] { "payload" }, "bill");
        Assert.True(result.Ok, result.Error); Assert.Contains("20261110_123456_0000000Z_", result.Value!);
        Assert.EndsWith(".pdf", result.Value!);
    }


    [Fact]
    public async Task TwoRequestsWithTheSameForcedNameCannotReplaceEachOther()
    {
        using var f = new PdfFixture(); var store = new FaultStore { Id = () => FixedId };
        var service = f.Service(store);
        using var start = new ManualResetEventSlim(false);
        var tasks = Enumerable.Range(0, 2).Select(i => Task.Run(() =>
        {
            start.Wait();
            return (Index: i, Result: service.PreparePdf("Bill", new[] { "request " + i }, "bill.pdf"));
        })).ToArray();
        start.Set(); var results = await Task.WhenAll(tasks);
        var winner = Assert.Single(results.Where(item => item.Result.Ok));
        var refused = Assert.Single(results.Where(item => !item.Result.Ok));
        Assert.Null(refused.Result.Value);
        Assert.Equal(PdfWriter.Write("Bill", new[] { "request " + winner.Index }), File.ReadAllBytes(winner.Result.Value!));
        Assert.Single(f.Files()); Assert.Empty(Directory.GetFiles(f.Folder, "*.partial"));
    }

    [Fact]
    public void PublicationSeesACompleteClosedStagingFile()
    {
        using var f = new PdfFixture(); var observed = false;
        var expected = PdfWriter.Write("Bill", new[] { "payload" });
        var store = new FaultStore { BeforePublish = path =>
        {
            Assert.False(File.Exists(path));
            // Opening exclusively is only possible after the original writer has closed.
            using var read = new FileStream(path + ".partial", FileMode.Open, FileAccess.Read, FileShare.None);
            using var bytes = new MemoryStream(); read.CopyTo(bytes);
            Assert.Equal(expected, bytes.ToArray()); observed = true;
        } };
        var result = f.Service(store).PreparePdf("Bill", new[] { "payload" }, "bill.pdf");
        Assert.True(result.Ok, result.Error); Assert.True(observed);
    }

    [Fact]
    public void ExclusiveStagingAndFinalMoveRefuseExistingRealFiles()
    {
        using var f = new PdfFixture(); var store = new PdfExportFileStore();
        var stage = Path.Combine(f.Folder, "new.partial"); var final = Path.Combine(f.Folder, "old.pdf");
        File.WriteAllText(stage, "new sentinel"); File.WriteAllText(final, "old sentinel");
        Assert.Throws<IOException>(() => store.CreateNew(stage));
        Assert.Throws<IOException>(() => store.Publish(stage, final));
        Assert.Equal("new sentinel", File.ReadAllText(stage)); Assert.Equal("old sentinel", File.ReadAllText(final));
    }
}
