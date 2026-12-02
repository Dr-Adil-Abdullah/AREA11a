using System.IO;
using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Photo integrity and folder accounting (حصہ ۱۰). The Add path may store only
/// bytes that look like the picture the name claims; the owner-only folder audit is read-only
/// and never deletes anything.
/// </summary>
public sealed class PhotoIntegrityTests
{
    // ============================== the integrity gate ==============================

    [Theory]
    [InlineData(".jpg")]
    [InlineData(".jpeg")]
    [InlineData(".png")]
    [InlineData(".bmp")]
    [InlineData(".gif")]
    public void ValidMinimalImagesAreAccepted(string extension)
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var path = folders.SourceFile("box" + extension);

        var added = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product, path);

        Assert.True(added.Ok, added.Error);
        Assert.Single(Directory.GetFiles(folders.PhotoFolder));
    }

    [Theory]
    [InlineData(".jpg", "%PDF-1.4 renamed document, definitely not a jpeg")]
    [InlineData(".jpeg", "PK\\u0003\\u0004 zip renamed to a photo")]
    [InlineData(".png", "this is plain text with a .png name")]
    [InlineData(".bmp", "MZ executable renamed to a bmp")]
    [InlineData(".gif", "GIF89a is not enough - the trailer is missing and this is really text")]
    public void RenamedOrHalfCopiedFilesAreRefusedBeforeAnythingIsCopied(string extension, string payload)
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var path = folders.SourceFile("sneaky" + extension, payload);

        var added = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product, path);

        Assert.False(added.Ok);
        Assert.True(added.NoCommitConfirmed);
        Assert.Contains("not a real", added.Error);
        Assert.Empty(Directory.GetFiles(folders.PhotoFolder));
        Assert.Equal(0L, folders.Rows(test, "SELECT COUNT(1) FROM photos;"));
    }

    [Fact]
    public void ATruncatedJpegIsRefused()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var path = Path.Combine(folders.SourceFolder, "truncated.jpg");
        // Valid header, no FF D9 end marker anywhere - the classic half-copied camera file.
        File.WriteAllBytes(path, new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 });

        var added = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product, path);

        Assert.False(added.Ok);
        Assert.Empty(Directory.GetFiles(folders.PhotoFolder));
        Assert.Equal(0L, folders.Rows(test, "SELECT COUNT(1) FROM photos;"));
    }

    [Fact]
    public void ATruncatedPngIsRefused()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var path = Path.Combine(folders.SourceFolder, "truncated.png");
        // Real signature, then nothing - the IEND chunk never arrived.
        File.WriteAllBytes(path, new byte[]
        {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52
        });

        var added = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product, path);

        Assert.False(added.Ok);
        Assert.Contains("not a real", added.Error);
        Assert.Empty(Directory.GetFiles(folders.PhotoFolder));
    }

    [Fact]
    public void TheSourceFileIsNeverTouchedByAFailedIntegrityCheck()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var path = folders.SourceFile("evidence.jpg", "not really a picture");

        var added = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product, path);

        Assert.False(added.Ok);
        Assert.True(File.Exists(path));
        Assert.Equal("not really a picture", File.ReadAllText(path));
    }

    // ============================== the folder audit ==============================

    [Fact]
    public void AuditFolderCountsReferencedHiddenMissingAndUnreferenced()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var photos = folders.Photos(test);
        var first = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("a.jpg")).Value!;
        photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("b.jpg"));
        photos.Hide(TestData.Owner, first.Id);

        // One referenced file goes missing from disk; one stray file and one historical icon appear.
        File.Delete(first.FullPath);
        File.WriteAllText(Path.Combine(folders.PhotoFolder, "orphan-copy.jpg"), "retained after an unknown outcome");
        File.WriteAllText(Path.Combine(folders.PhotoFolder, "area11-icon-0123456789abcdef0123456789abcdef.ico"), "historical icon");

        var audit = photos.AuditFolder(TestData.Owner);

        Assert.True(audit.Ok, audit.Error);
        Assert.Equal(1, audit.Value!.ReferencedActive);
        Assert.Equal(1, audit.Value.ReferencedHidden);
        Assert.Equal(1, audit.Value.MissingCount);
        Assert.Contains(first.FileName, audit.Value.MissingFiles);
        Assert.DoesNotContain("area11-icon-0123456789abcdef0123456789abcdef.ico", audit.Value.UnreferencedFiles);
        Assert.Contains("orphan-copy.jpg", audit.Value.UnreferencedFiles);
        Assert.True(audit.Value.UnreferencedBytes > 0);
    }

    [Fact]
    public void AuditFolderRefusesNonOwnerAccounts()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("a.jpg"));

        var cashierAudit = folders.Photos(test).AuditFolder(TestData.Cashier(test));

        Assert.False(cashierAudit.Ok);
        Assert.Contains("owner", cashierAudit.Error);
        Assert.Equal(0L, folders.Rows(test, "SELECT COUNT(1) FROM audit_logs WHERE action = 'photo_folder_audit';"));
    }

    [Fact]
    public void AuditFolderNeverDeletesAndWritesOneAuditRow()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var photos = folders.Photos(test);
        photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("a.jpg"));
        var stray = Path.Combine(folders.PhotoFolder, "stray.jpg");
        File.WriteAllBytes(stray, TestData.MinimalImageBytes(".jpg"));

        var audit = photos.AuditFolder(TestData.Owner);

        Assert.True(audit.Ok, audit.Error);
        Assert.True(File.Exists(stray));
        Assert.Equal(1L, folders.Rows(test, "SELECT COUNT(1) FROM audit_logs WHERE action = 'photo_folder_audit';"));
    }

    [Fact]
    public void AuditFolderSurvivesTheFolderBeingMissing()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var photos = folders.Photos(test);
        var added = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("a.jpg")).Value!;

        Directory.Delete(folders.PhotoFolder, recursive: true);

        var audit = photos.AuditFolder(TestData.Owner);

        Assert.True(audit.Ok, audit.Error);
        Assert.Equal(1, audit.Value!.ReferencedActive);
        Assert.Contains(added.FileName, audit.Value.MissingFiles);
    }

    // ============================== locked source / replaced folder ==============================

    [Fact]
    public void ExclusiveLockOnTheSourceFileIsARefusalNotACrash()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var source = folders.SourceFile("locked.jpg");

        // This process holds the file open with FileShare.None - .NET enforces that in-process
        // on every OS, and Windows hard-enforces it cross-process. The head-check open must fail,
        // the error must be reported, and nothing may be copied or written to the database.
        using (new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var added = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product, source);

            Assert.False(added.Ok);
            Assert.True(added.NoCommitConfirmed);
            Assert.Contains("could not be read", added.Error);
        }

        Assert.Equal(0L, folders.Rows(test, "SELECT COUNT(1) FROM photos;"));
        Assert.Empty(Directory.GetFiles(folders.PhotoFolder));
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void ThePhotosFolderPathReplacedByAFileAfterStartupIsARefusalNotACrash()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var source = folders.SourceFile("loose.jpg");
        var photos = folders.Photos(test);

        // The service exists and the folder was fine at startup (the ctor creates it). Someone
        // then removed the folder from outside and dropped a file at the same path. The Add path
        // recreates the folder right before the copy; CreateDirectory must surface an ordinary
        // I/O error, and Add must report it as a normal refusal - not a crash, no partial copy.
        Directory.Delete(folders.PhotoFolder, recursive: true);
        File.WriteAllBytes(folders.PhotoFolder, TestData.MinimalImageBytes(".png"));

        var added = photos.Add(TestData.Owner, PhotoEntity.Product, product, source);

        Assert.False(added.Ok);
        Assert.True(added.NoCommitConfirmed);
        Assert.True(added.Error.Length > 0);
        Assert.Equal(0L, folders.Rows(test, "SELECT COUNT(1) FROM photos;"));
        Assert.True(File.Exists(source));
        Assert.Equal(TestData.MinimalImageBytes(".png"), File.ReadAllBytes(folders.PhotoFolder));
    }

    [Fact]
    public void ThePhotosFolderPathIsAFileAtStartupDoesNotStopTheService()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoIntegrityFixture();

        var product = TestData.AddProduct(test);
        var source = folders.SourceFile("loose.jpg");

        // The folder was fine when everything was written yesterday, but this morning the path
        // holds a file (someone copied something to the wrong place). The service must construct
        // and the audit must report - the app must get as far as the owner seeing the problem.
        Directory.Delete(folders.PhotoFolder, recursive: true);
        File.WriteAllBytes(folders.PhotoFolder, TestData.MinimalImageBytes(".png"));

        var photos = folders.Photos(test);

        var audit = photos.AuditFolder(TestData.Owner);

        Assert.True(audit.Ok, audit.Error);

        var added = photos.Add(TestData.Owner, PhotoEntity.Product, product, source);

        Assert.False(added.Ok);
        Assert.True(added.NoCommitConfirmed);
        Assert.Equal(0L, folders.Rows(test, "SELECT COUNT(1) FROM photos;"));
    }

    /// <summary>One throw-away source folder and one photo folder per test.</summary>
    private sealed class PhotoIntegrityFixture : IDisposable
    {
        private readonly string _root;

        public PhotoIntegrityFixture()
        {
            _root = Path.Combine(Path.GetTempPath(), "area11-photo-integrity-tests", Guid.NewGuid().ToString("N"));
            PhotoFolder = Path.Combine(_root, "photos");
            SourceFolder = Path.Combine(_root, "source");

            Directory.CreateDirectory(PhotoFolder);
            Directory.CreateDirectory(SourceFolder);
        }

        public string PhotoFolder { get; }

        public string SourceFolder { get; }

        public PhotoService Photos(TestDatabase test) =>
            new(test.Database, test.Audit,
                new PermissionService(test.Database, test.Log, test.Audit), test.Log, PhotoFolder);

        public string SourceFile(string name, string? text = null)
        {
            var path = Path.Combine(SourceFolder, name);
            if (text is not null)
            {
                File.WriteAllText(path, text);
            }
            else
            {
                File.WriteAllBytes(path, TestData.MinimalImageBytes(Path.GetExtension(name)));
            }

            return path;
        }

        public long Rows(TestDatabase test, string sql)
        {
            using var connection = test.Database.Open();

            return Convert.ToInt64(test.Database.Scalar(connection, sql) ?? 0);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_root, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Windows may still hold a file; %TEMP% is swept later.
            }
        }
    }
}
