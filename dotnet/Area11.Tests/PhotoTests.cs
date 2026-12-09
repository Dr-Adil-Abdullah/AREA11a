using System.IO;
using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Photos of medicines, customers and suppliers (F-41, Spec 17.1 &amp; D-21). The promises:
///
///   1. the picture is **copied** into `data/photos` and only its **name** is stored - never a path,
///      or a backup restored on another computer would point at a folder that does not exist;
///   2. **nothing is deleted**: "put away" hides the photo, keeps the row and keeps the file, and the
///      black box says who did it;
///   3. a wrong kind of file, an empty file or one bigger than the limit is refused **before**
///      anything is copied, so the folder cannot fill up with mistakes;
///   4. a record keeps at most six photos - the owner asked for two or three, and a short list is
///      the point;
///   5. permission follows the record: the cashier may see a customer's picture, not the stock's.
/// </summary>
public sealed class PhotoTests
{
    // ============================== adding ==============================

    [Fact]
    public void APhotoIsCopiedInAndOnlyItsNameIsStored()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();

        var product = TestData.AddProduct(test, name: "Panadol 500mg");

        var added = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("box.jpg"));

        Assert.True(added.Ok, added.Error);

        // The original is still where the owner had it; the shop has its own copy.
        Assert.True(File.Exists(folders.SourceFile("box.jpg")));
        Assert.True(File.Exists(added.Value!.FullPath));
        Assert.StartsWith(folders.PhotoFolder, added.Value.FullPath);

        // A path is never stored: the row carries a bare file name (rule U-19).
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), added.Value.FileName);
        Assert.Contains("product-" + product, added.Value.FileName);

        Assert.Equal(1L, folders.Rows(test, "SELECT COUNT(1) FROM photos;"));
        Assert.Equal(1L, folders.Rows(test, "SELECT COUNT(1) FROM audit_logs WHERE action = 'photo_add';"));
    }

    [Fact]
    public void ABadFileIsRefusedBeforeAnythingIsCopied()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();

        var product = TestData.AddProduct(test);

        var text = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product,
            folders.SourceFile("notes.txt", "this is not a picture"));

        Assert.False(text.Ok);
        Assert.Contains("picture", text.Error);

        var empty = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product,
            folders.SourceFile("empty.jpg", string.Empty));

        Assert.False(empty.Ok);
        Assert.Contains("empty", empty.Error);

        Assert.Equal(0L, folders.Rows(test, "SELECT COUNT(1) FROM photos;"));
        Assert.Empty(Directory.GetFiles(folders.PhotoFolder));
    }

    [Fact]
    public void AHugeFileIsRefusedByItsSize()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();

        var product = TestData.AddProduct(test);
        var big = folders.SourceFile("huge.jpg");

        // 13 MB of zeros - longer than the 12 MB limit, and cheap to write.
        using (var stream = new FileStream(big, FileMode.Create, FileAccess.Write))
        {
            stream.SetLength(PhotoService.MaxBytes + 1024 * 1024);
        }

        var added = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, product, big);

        Assert.False(added.Ok);
        Assert.Contains("limit", added.Error);
        Assert.Empty(Directory.GetFiles(folders.PhotoFolder));
    }

    [Fact]
    public void APhotoNeedsARealRecord()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();

        var added = folders.Photos(test).Add(TestData.Owner, PhotoEntity.Product, 9999, folders.SourceFile("box.jpg"));

        Assert.False(added.Ok);
        Assert.Empty(Directory.GetFiles(folders.PhotoFolder));
    }

    [Fact]
    public void ARecordKeepsAtMostSixPhotos()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();

        var product = TestData.AddProduct(test);
        var photos = folders.Photos(test);

        for (var index = 1; index <= PhotoService.MaxPerRecord; index++)
        {
            var added = photos.Add(TestData.Owner, PhotoEntity.Product, product,
                folders.SourceFile("photo-" + index + ".jpg"));

            Assert.True(added.Ok, added.Error);
        }

        var seventh = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("photo-7.jpg"));

        Assert.False(seventh.Ok);
        Assert.Contains("Put one away", seventh.Error);
        Assert.Equal(PhotoService.MaxPerRecord, Directory.GetFiles(folders.PhotoFolder).Length);
    }

    // ============================== putting away ==============================

    [Fact]
    public void PutAwayHidesThePhotoButDeletesNothing()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();

        var product = TestData.AddProduct(test);
        var photos = folders.Photos(test);

        var added = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("box.jpg"));
        Assert.True(added.Ok, added.Error);

        var hidden = photos.Hide(TestData.Owner, added.Value!.Id);
        Assert.True(hidden.Ok, hidden.Error);

        // Gone from the list, still on the disk, still in the table.
        Assert.Empty(photos.List(TestData.Owner, PhotoEntity.Product, product).Value!);
        Assert.True(File.Exists(added.Value.FullPath));
        Assert.Equal(1L, folders.Rows(test, "SELECT COUNT(1) FROM photos;"));
        Assert.Equal(0L, folders.Rows(test, "SELECT active FROM photos;"));
        Assert.Equal(1L, folders.Rows(test, "SELECT COUNT(1) FROM audit_logs WHERE action = 'photo_hide';"));

        // And it comes back with the same file, not a copy.
        Assert.True(photos.Restore(TestData.Owner, added.Value.Id).Ok);

        var back = photos.List(TestData.Owner, PhotoEntity.Product, product).Value!;
        Assert.Single(back);
        Assert.Equal(added.Value.FileName, back[0].FileName);
        Assert.Equal(1L, folders.Rows(test, "SELECT COUNT(1) FROM audit_logs WHERE action = 'photo_restore';"));
    }

    [Fact]
    public void TheShowHiddenSwitchListsPutAwayPhotosToo()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();

        var customer = TestData.AddCustomer(test);
        var photos = folders.Photos(test);

        var added = photos.Add(TestData.Owner, PhotoEntity.Customer, customer, folders.SourceFile("face.jpg"));
        Assert.True(added.Ok, added.Error);
        Assert.True(photos.Hide(TestData.Owner, added.Value!.Id).Ok);

        var all = photos.List(TestData.Owner, PhotoEntity.Customer, customer, includeHidden: true);

        Assert.True(all.Ok, all.Error);
        Assert.Single(all.Value!);
        Assert.False(all.Value![0].IsActive);
        Assert.Contains("put away", all.Value[0].StateLabel);
    }

    [Fact]
    public void TheGalleryReadsInTheOrderThePhotosWereAdded()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();

        var supplier = TestData.AddSupplier(test);
        var photos = folders.Photos(test);

        foreach (var name in new[] { "front.jpg", "back.jpg", "strip.jpg" })
        {
            Assert.True(photos.Add(TestData.Owner, PhotoEntity.Supplier, supplier, folders.SourceFile(name)).Ok);
        }

        var list = photos.List(TestData.Owner, PhotoEntity.Supplier, supplier);

        Assert.True(list.Ok, list.Error);
        Assert.Equal(new[] { 1, 2, 3 }, list.Value!.Select(photo => photo.SortOrder).ToArray());
    }

    // ============================== permissions ==============================

    [Fact]
    public void TheCashierSeesACustomersPhotoButNotTheStock()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();

        var cashier = TestData.Cashier(test);
        var customer = TestData.AddCustomer(test);
        var product = TestData.AddProduct(test);

        var photos = folders.Photos(test);

        Assert.False(photos.Add(cashier, PhotoEntity.Product, product, folders.SourceFile("box.jpg")).Ok);

        var customerPhoto = photos.Add(cashier, PhotoEntity.Customer, customer, folders.SourceFile("face.jpg"));
        Assert.True(customerPhoto.Ok, customerPhoto.Error);

        // A cashier may look at the khata, so the customer's picture is his business as well.
        Assert.Single(photos.List(cashier, PhotoEntity.Customer, customer).Value!);

        // The stock's pictures are the owner's and the salesman's.
        Assert.False(photos.List(cashier, PhotoEntity.Product, product).Ok);
    }

    [Fact]
    public void AnUnknownKindOfRecordIsRefused()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();

        var added = folders.Photos(test).Add(TestData.Owner, "spaceship", 1, folders.SourceFile("box.jpg"));

        Assert.False(added.Ok);
        Assert.Equal(0L, folders.Rows(test, "SELECT COUNT(1) FROM photos;"));
    }

    // ============================== portion 17: covers ==============================

    [Fact]
    public void CoverPathReturnsNullForEmptyOrMissingAndTheFullPathOtherwise()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var photos = folders.Photos(test);

        Assert.Null(photos.CoverPath(null));
        Assert.Null(photos.CoverPath(string.Empty));
        Assert.Null(photos.CoverPath("   "));
        Assert.Null(photos.CoverPath("gone.jpg"));

        var product = TestData.AddProduct(test);
        var added = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("box.jpg")).Value!;

        Assert.Equal(added.FullPath, photos.CoverPath(added.FileName));
    }

    [Fact]
    public void CoversForReturnsOneCoverPerProductInASingleCall()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var photos = folders.Photos(test);
        var first = TestData.AddProduct(test, name: "First");
        var second = TestData.AddProduct(test, name: "Second");
        var bare = TestData.AddProduct(test, name: "Bare");

        photos.Add(TestData.Owner, PhotoEntity.Product, first, folders.SourceFile("first-a.jpg"));
        var cover = photos.Add(TestData.Owner, PhotoEntity.Product, first, folders.SourceFile("first-b.jpg")).Value!;
        var single = photos.Add(TestData.Owner, PhotoEntity.Product, second, folders.SourceFile("second.jpg")).Value!;
        Assert.True(photos.SetProductCover(TestData.Owner, cover.Id).Ok);

        // Duplicates, blanks and strangers ride along; the answer holds only real covers.
        var covers = photos.CoversFor(TestData.Owner, PhotoEntity.Product,
            new[] { first, second, bare, first, 0, -5, 999999 });

        Assert.Equal(2, covers.Count);
        Assert.Equal(cover.FullPath, covers[first]);
        Assert.Equal(single.FullPath, covers[second]);
    }

    [Fact]
    public void CoversForSkipsPhotosWhoseFileIsGone()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var photos = folders.Photos(test);
        var product = TestData.AddProduct(test);
        var added = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("box.jpg")).Value!;

        Assert.True(photos.CoversFor(TestData.Owner, PhotoEntity.Product, new[] { product })
            .TryGetValue(product, out _));

        File.Delete(added.FullPath);

        Assert.Empty(photos.CoversFor(TestData.Owner, PhotoEntity.Product, new[] { product }));
    }

    [Fact]
    public void CoversForKeepsTheGalleriesPermissionRuleForPeople()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var photos = folders.Photos(test);
        var cashier = TestData.Cashier(test);
        var staff = photos.Add(TestData.Owner, PhotoEntity.User, cashier.Id, folders.SourceFile("staff.jpg")).Value!;

        // The owner sees the staff cover; the cashier has no staff gallery, so no staff covers.
        Assert.Equal(staff.FullPath,
            photos.CoversFor(TestData.Owner, PhotoEntity.User, new[] { cashier.Id })[cashier.Id]);
        Assert.Empty(photos.CoversFor(cashier, PhotoEntity.User, new[] { cashier.Id }));

        // Unknown kinds and empty asks answer empty - a list must never fail over decoration.
        Assert.Empty(photos.CoversFor(TestData.Owner, "spaceship", new[] { cashier.Id }));
        Assert.Empty(photos.CoversFor(TestData.Owner, PhotoEntity.Product, Array.Empty<int>()));
    }

    // ============================== helpers ==============================

    [Fact]
    public void ProductCoverReordersWithoutDeletingFilesAndRestoringOldPhotoDoesNotStealIt()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var product = TestData.AddProduct(test);
        var photos = folders.Photos(test);
        var first = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("first.jpg")).Value!;
        var second = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("second.jpg")).Value!;
        var third = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("third.jpg")).Value!;
        Assert.True(photos.Hide(TestData.Owner, first.Id).Ok);
        Assert.True(photos.SetProductCover(TestData.Owner, third.Id).Ok);
        Assert.True(photos.Restore(TestData.Owner, first.Id).Ok);
        var result = photos.List(TestData.Owner, PhotoEntity.Product, product).Value!;
        Assert.Equal(new[] { third.Id, first.Id, second.Id }, result.Select(row => row.Id).ToArray());
        Assert.Equal(3, Directory.GetFiles(folders.PhotoFolder).Length);
        Assert.Equal(1L, folders.Rows(test, "SELECT COUNT(*) FROM audit_logs WHERE action = 'photo_cover_changed';"));
        Assert.True(photos.SetProductCover(TestData.Owner, third.Id).Ok);
        Assert.Equal(1L, folders.Rows(test, "SELECT COUNT(*) FROM audit_logs WHERE action = 'photo_cover_changed';"));
    }

    [Fact]
    public void ProductCoverRejectsUnauthorizedHiddenMissingAndOtherEntityPhotos()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var product = TestData.AddProduct(test);
        var customer = TestData.AddCustomer(test);
        var photos = folders.Photos(test);
        var first = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("first.jpg")).Value!;
        var second = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("second.jpg")).Value!;
        var person = photos.Add(TestData.Owner, PhotoEntity.Customer, customer, folders.SourceFile("customer.jpg")).Value!;
        Assert.False(photos.SetProductCover(TestData.Cashier(test), second.Id).Ok);
        Assert.False(photos.SetProductCover(TestData.Owner, person.Id).Ok);
        Assert.True(photos.Hide(TestData.Owner, second.Id).Ok);
        Assert.False(photos.SetProductCover(TestData.Owner, second.Id).Ok);
        Assert.True(photos.Restore(TestData.Owner, second.Id).Ok);
        File.Delete(second.FullPath);
        Assert.False(photos.SetProductCover(TestData.Owner, second.Id).Ok);
        Assert.Equal(first.Id, photos.List(TestData.Owner, PhotoEntity.Product, product).Value![0].Id);
        Assert.Equal(0L, folders.Rows(test, "SELECT COUNT(*) FROM audit_logs WHERE action = 'photo_cover_changed';"));
    }

    [Fact]
    public void StaffPhotosRequireStaffPermissionButOwnAvatarIsVisibleToSignedInPerson()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var cashier = TestData.Cashier(test);
        var other = TestData.AddUser(test, "salesman");
        var photos = folders.Photos(test);
        var added = photos.Add(TestData.Owner, PhotoEntity.User, cashier.Id, folders.SourceFile("staff.jpg"));
        Assert.True(added.Ok, added.Error);
        Assert.Equal(added.Value!.FullPath, photos.OwnAvatar(cashier).Value);
        Assert.False(photos.List(cashier, PhotoEntity.User, other.Id).Ok);
        Assert.False(photos.List(cashier, PhotoEntity.User, cashier.Id).Ok);
        Assert.False(photos.Add(cashier, PhotoEntity.User, other.Id, folders.SourceFile("other.jpg")).Ok);
        Assert.False(photos.OwnAvatar(other).Ok);
        Assert.True(photos.Hide(TestData.Owner, added.Value.Id).Ok);
        Assert.False(photos.OwnAvatar(cashier).Ok);
        Assert.True(File.Exists(added.Value.FullPath));
    }

    [Fact]
    public void StaffAvatarRejectsInactiveAccountsAndUnsafeOrMissingFiles()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var cashier = TestData.Cashier(test);
        var photos = folders.Photos(test);
        var added = photos.Add(TestData.Owner, PhotoEntity.User, cashier.Id, folders.SourceFile("staff.jpg")).Value!;
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE photos SET file_name = '../other.jpg' WHERE id = @id;", new { id = added.Id }));
        Assert.False(photos.OwnAvatar(cashier).Ok);
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE photos SET file_name = @name WHERE id = @id;", new { name = added.FileName, id = added.Id }));
        File.Delete(added.FullPath);
        Assert.False(photos.OwnAvatar(cashier).Ok);
        File.WriteAllText(added.FullPath, "restored for inactive-account check");
        Assert.True(photos.OwnAvatar(cashier).Ok);
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE users SET active = 0 WHERE id = @id;", new { id = cashier.Id }));
        Assert.False(photos.OwnAvatar(cashier).Ok);
    }

    [Fact]
    public void ThumbnailsNeverResolveAnExistingFileOutsidePhotoFolder()
    {
        using var test = new TestDatabase(); using var folders = new PhotoFolders();
        var source = folders.SourceFile("outside.jpg"); var photos = folders.Photos(test);
        Assert.True(File.Exists(source));
        Assert.Null(photos.CoverPath(source));
        Assert.Null(photos.CoverPath("../source/outside.jpg"));
        Assert.Null(photos.CoverPath("..\\source\\outside.jpg"));
        Assert.Null(photos.CoverPath("C:outside.jpg"));
        Assert.Null(photos.CoverPath("\\\\server\\share\\outside.jpg"));
    }

    [Fact]
    public void GalleryRowsCannotCarryAnOutsideFullPath()
    {
        using var test = new TestDatabase(); using var folders = new PhotoFolders();
        var product = TestData.AddProduct(test); var photos = folders.Photos(test);
        var added = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("gallery.jpg")).Value!;
        test.Database.Tx(c => { test.Database.Execute(c,
            "UPDATE photos SET file_name=@path WHERE id=@id;", new { path = folders.SourceFile("outside.jpg"), id = added.Id }); });
        var result = photos.List(TestData.Owner, PhotoEntity.Product, product);
        Assert.True(result.Ok, result.Error);
        Assert.False(result.Value!.Single().Exists);
        Assert.Equal(string.Empty, result.Value.Single().FullPath);
        Assert.False(photos.PathOf(TestData.Owner, added.Id).Ok);
    }

    [Fact]
    public void BulkCoversIgnoreUnsafeStoredNames()
    {
        using var test = new TestDatabase(); using var folders = new PhotoFolders();
        var product = TestData.AddProduct(test); var photos = folders.Photos(test);
        var added = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("cover.jpg")).Value!;
        test.Database.Tx(c => { test.Database.Execute(c,
            "UPDATE photos SET file_name=@path WHERE id=@id;", new { path = folders.SourceFile("outside.jpg"), id = added.Id }); });
        Assert.Empty(photos.CoversFor(TestData.Owner, PhotoEntity.Product, new[] { product }));
    }

    [Fact]
    public void ChoosingCoverCannotBlessAnOutsideFile()
    {
        using var test = new TestDatabase(); using var folders = new PhotoFolders();
        var product = TestData.AddProduct(test); var photos = folders.Photos(test);
        var added = photos.Add(TestData.Owner, PhotoEntity.Product, product, folders.SourceFile("cover.jpg")).Value!;
        test.Database.Tx(c => { test.Database.Execute(c,
            "UPDATE photos SET file_name=@path WHERE id=@id;", new { path = folders.SourceFile("outside.jpg"), id = added.Id }); });
        Assert.False(photos.SetProductCover(TestData.Owner, added.Id).Ok);
        Assert.True(File.Exists(added.FullPath)); // no cleanup/deletion of any historical row or file
    }

    [Fact]
    public void StaffAvatarRejectsDriveRelativeAndNetworkNames()
    {
        using var test = new TestDatabase(); using var folders = new PhotoFolders();
        var cashier = TestData.Cashier(test); var photos = folders.Photos(test);
        var added = photos.Add(TestData.Owner, PhotoEntity.User, cashier.Id, folders.SourceFile("staff.jpg")).Value!;
        foreach (var name in new[] { "C:outside.jpg", "\\\\server\\share\\outside.jpg", "../source/outside.jpg" })
        {
            test.Database.Tx(c => { test.Database.Execute(c,
                "UPDATE photos SET file_name=@name WHERE id=@id;", new { name, id = added.Id }); });
            Assert.False(photos.OwnAvatar(cashier).Ok);
        }
    }

    /// <summary>One throw-away photo folder and one source folder per test.</summary>
    private sealed class PhotoFolders : IDisposable
    {
        private readonly string _root;

        public PhotoFolders()
        {
            _root = Path.Combine(Path.GetTempPath(), "area11-photo-tests", Guid.NewGuid().ToString("N"));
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

        /// <summary>A file in the "owner's phone" folder. A picture name gets minimal valid bytes;
        /// explicit text means "not a picture on purpose".</summary>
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
                // Windows may still hold a file; %TEMP% is swept by the next run.
            }
        }
    }
}
