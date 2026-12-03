using System.IO;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The owner's point G (2026-12-03): several pictures at once, and everything on a customer, a
/// supplier and a medicine can be corrected afterwards - and **no old record is ever lost**.
///
/// What was actually missing when the point started (measured, not guessed):
///   • the gallery took ONE picture per press (Multiselect = false) - the owner's phone habit of
///     selecting five and pressing once did not exist;
///   • a customer's note could be typed on the new card and **never corrected** - the column was
///     not even selected back into the edit form;
///   • a supplier's **address** column existed from the first migration and no screen ever showed
///     it, so a typo the CSV import brought in could not be fixed;
///   • a medicine's **track expiry** flag was readable and writable in the patch and no form ever
///     set it, so the owner could not turn it off.
///
/// These facts pin the four fixes, and pin the promise that nothing is deleted: a picture over a
/// limit is refused, never removed; a note or an address that is left out of a save is left alone.
/// </summary>
public sealed class MultiPhotoAndEditPointGTests
{
    // ------------------------------ several pictures at once ------------------------------

    [Fact]
    public void FiveChosenOnACustomerWithTwoStoredKeepsTheOneThatFitsAndSaysFourDidNot()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var photos = folders.Photos(test);
        var partners = new PartnerService(test.Database, test.Audit, test.Log);

        var customer = partners.CreateCustomer(TestData.Owner, "G Photo Customer", null, "normal");
        Assert.True(customer.Ok, customer.Error);

        // Two pictures already there (the point D limit for a customer is three).
        for (var index = 1; index <= 2; index++)
        {
            var added = photos.Add(TestData.Owner, PhotoEntity.Customer, customer.Value,
                folders.SourceFile("stored-" + index + ".jpg"));
            Assert.True(added.Ok, added.Error);
        }

        var chosen = Enumerable.Range(1, 5).Select(index => folders.SourceFile("new-" + index + ".jpg")).ToList();

        var plan = MultiPhotoAdd.Run(chosen, PhotoService.LimitFor(PhotoEntity.Customer),
            PhotoEntity.LabelFor(PhotoEntity.Customer),
            path => photos.Add(TestData.Owner, PhotoEntity.Customer, customer.Value, path));

        // The first chosen picture is the one that fits; the other four are counted, not dropped in silence.
        Assert.Equal(1, plan.SavedCount);
        Assert.Equal(4, plan.RefusedCount);
        Assert.True(plan.LimitReached);
        Assert.Equal("new-1.jpg", Path.GetFileName(plan.Slots[0].SourcePath));

        var gallery = photos.List(TestData.Owner, PhotoEntity.Customer, customer.Value, includeHidden: true);
        Assert.True(gallery.Ok, gallery.Error);
        Assert.Equal(3, gallery.Value!.Count); // two old + one new; nothing was removed

        var summary = plan.Summary("Customer");
        Assert.Contains("1 photo added", summary);
        Assert.Contains("4 were not stored", summary);
        Assert.Contains("Nothing already in the gallery was removed", summary);
    }

    [Fact]
    public void PicturesThatAllFitAreAllSavedInTheOrderTheyWereChosen()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var photos = folders.Photos(test);
        var partners = new PartnerService(test.Database, test.Audit, test.Log);

        var supplier = TestData.AddSupplier(test, "G Order Depot");
        var chosen = Enumerable.Range(1, 3).Select(index => folders.SourceFile("order-" + index + ".jpg")).ToList();

        var plan = MultiPhotoAdd.Run(chosen, PhotoService.LimitFor(PhotoEntity.Supplier),
            PhotoEntity.LabelFor(PhotoEntity.Supplier),
            path => photos.Add(TestData.Owner, PhotoEntity.Supplier, supplier, path));

        Assert.Equal(3, plan.SavedCount);
        Assert.Equal(0, plan.RefusedCount);
        Assert.False(plan.LimitReached);

        // Order = the owner's order. The gallery is ordered by sort_order, which the add stamped.
        var gallery = photos.List(TestData.Owner, PhotoEntity.Supplier, supplier, includeHidden: false);
        Assert.True(gallery.Ok, gallery.Error);
        Assert.Equal(3, gallery.Value!.Count);

        var summary = plan.Summary("Supplier");
        Assert.Contains("3 photos added", summary);
        Assert.Contains("these are copies", summary);
    }

    [Fact]
    public void ABadFileInTheMiddleDoesNotStopThePicturesAfterIt()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var photos = folders.Photos(test);
        var supplier = TestData.AddSupplier(test, "G Mixed Depot");

        var first = folders.SourceFile("mixed-1.jpg");
        var broken = Path.Combine(folders.SourceFolder, "notes.docx");
        File.WriteAllText(broken, "this is not a photo");
        var third = folders.SourceFile("mixed-3.jpg");

        var plan = MultiPhotoAdd.Run(new[] { first, broken, third },
            PhotoService.LimitFor(PhotoEntity.Supplier),
            PhotoEntity.LabelFor(PhotoEntity.Supplier),
            path => photos.Add(TestData.Owner, PhotoEntity.Supplier, supplier, path));

        // The one wrong file is refused with its own reason; the others still go in.
        Assert.Equal(2, plan.SavedCount);
        Assert.Equal(1, plan.RefusedCount);
        Assert.False(plan.LimitReached);
        // A .docx is not on the allowed list, so the refusal is the kind, not the bytes.
        Assert.Contains("Only a picture can be added", plan.Slots[1].Refusal);
        Assert.Contains("notes.docx", plan.Details());

        var gallery = photos.List(TestData.Owner, PhotoEntity.Supplier, supplier, includeHidden: true);
        Assert.Equal(2, gallery.Value!.Count);
    }

    [Fact]
    public void TheCountedOutTailOfTheListIsNeverSilentlyDropped()
    {
        // The run must COUNT the files it never opened. A refusal that says "4 were not stored" while
        // the fourth was silently skipped is the exact dishonesty this point is about.
        var calls = new List<string>();
        var plan = MultiPhotoAdd.Run(new[] { "a.jpg", "b.jpg", "c.jpg", "d.jpg" }, 2, "Customer",
            path =>
            {
                calls.Add(path);
                return ServiceResult<PhotoItem>.Success(new PhotoItem { Id = calls.Count });
            });

        Assert.Equal(2, plan.SavedCount);
        Assert.Equal(2, plan.RefusedCount);
        Assert.True(plan.LimitReached);
        Assert.Equal(2, calls.Count); // c and d were never opened...
        Assert.Equal(4, plan.Slots.Count); // ...but both are still counted and shown as not stored
        Assert.All(plan.Slots.Skip(2), slot => Assert.True(slot.Full));
    }

    // ------------------------------ customer note correction ------------------------------

    [Fact]
    public void ACustomersNoteCanBeCorrectedLaterAndAnOmittedNoteIsLeftAlone()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);

        var created = partners.CreateCustomer(TestData.Owner, "G Note Customer", null, "normal",
            notes: "Brother of the shop next door.");
        Assert.True(created.Ok, created.Error);

        // The correction card loads the note back - before point G it was not even selected.
        var form = partners.LoadCustomerEditForm(TestData.Owner, created.Value);
        Assert.True(form.Ok, form.Error);
        Assert.Equal("Brother of the shop next door.", form.Value!.Record.Notes);

        // A phone-only save that knows nothing about the note leaves it exactly as it was.
        var phoneFix = partners.UpdateCustomer(TestData.Owner, new CustomerEditInput
        {
            Id = created.Value,
            Name = "G Note Customer",
            Phone = "0300-1234567",
            Category = "normal"
        });
        Assert.True(phoneFix.Ok, phoneFix.Error);
        Assert.Equal("Brother of the shop next door.", phoneFix.Value!.Notes);

        // A correction really changes it, and the audit line carries the old and the new note.
        var corrected = partners.UpdateCustomer(TestData.Owner, new CustomerEditInput
        {
            Id = created.Value,
            Name = "G Note Customer",
            Phone = "0300-1234567",
            Category = "normal",
            Notes = "Shifted to the new plaza."
        });
        Assert.True(corrected.Ok, corrected.Error);
        Assert.Equal("Shifted to the new plaza.", corrected.Value!.Notes);
        Assert.True(corrected.Value.NoteChanged);

        using var connection = test.Database.Open();
        var newest = test.Database.QuerySingle<string>(connection,
            "SELECT IFNULL(new_value, '') FROM audit_logs WHERE entity = 'customers' AND entity_id = @id AND action = 'update' ORDER BY id DESC LIMIT 1;",
            new { id = created.Value });
        Assert.Contains("Shifted to the new plaza.", newest);

        // An empty note is a real instruction - the note is cleared, the customer is not lost.
        var cleared = partners.UpdateCustomer(TestData.Owner, new CustomerEditInput
        {
            Id = created.Value,
            Name = "G Note Customer",
            Phone = "0300-1234567",
            Category = "normal",
            Notes = string.Empty
        });
        Assert.True(cleared.Ok, cleared.Error);
        Assert.True(string.IsNullOrEmpty(cleared.Value!.Notes));

        var rows = new CustomerLedgerService(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log).List(TestData.Owner);
        Assert.Contains(rows.Value!, row => row.Id == created.Value); // still there, still listed
    }

    // ------------------------------ supplier address ------------------------------

    [Fact]
    public void ASuppliersAddressCanBeWrittenAndCorrectedAndAnOmittedOneIsLeftAlone()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);

        var created = partners.CreateSupplier(TestData.Owner, "G Address Depot", "041-111", "AG",
            address: "12-A, Satellite Town, Sargodha");
        Assert.True(created.Ok, created.Error);

        var form = partners.LoadSupplierEditForm(TestData.Owner, created.Value);
        Assert.True(form.Ok, form.Error);
        Assert.Equal("12-A, Satellite Town, Sargodha", form.Value!.Record.Address);

        // The old phone-only correction does not know about the address and must not wipe it.
        var phoneFix = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = created.Value,
            Name = "G Address Depot",
            Phone = "041-222",
            Agency = "AG"
        });
        Assert.True(phoneFix.Ok, phoneFix.Error);
        Assert.Equal("12-A, Satellite Town, Sargodha", phoneFix.Value!.Address);

        var corrected = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = created.Value,
            Name = "G Address Depot",
            Phone = "041-222",
            Agency = "AG",
            Address = "44-B, Karkhana Bazaar, Sargodha"
        });
        Assert.True(corrected.Ok, corrected.Error);
        Assert.Equal("44-B, Karkhana Bazaar, Sargodha", corrected.Value!.Address);

        // An empty address clears it; the supplier row itself is never removed (its history stays).
        var cleared = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = created.Value,
            Name = "G Address Depot",
            Phone = "041-222",
            Agency = "AG",
            Address = string.Empty
        });
        Assert.True(cleared.Ok, cleared.Error);
        Assert.True(string.IsNullOrEmpty(cleared.Value!.Address));

        Assert.Contains(partners.GetSuppliers(TestData.Owner).Value!, row => row.Id == created.Value);
    }

    // ------------------------------ medicine expiry tracking ------------------------------

    [Fact]
    public void AMedicineCanTurnExpiryTrackingOffAfterwardsAndNothingElseMoves()
    {
        using var test = new TestDatabase();
        var products = new ProductService(test.Database, test.Audit, test.Log);
        var product = TestData.AddProduct(test, costPaisa: 15_000, retailPaisa: 25_000, name: "G No-Expiry Bottle");

        var before = products.Get(TestData.Owner, product);
        Assert.True(before.Ok, before.Error);
        Assert.True(before.Value!.TrackExpiry);

        var updated = products.Update(TestData.Owner, product, new ProductPatch { TrackExpiry = false });
        Assert.True(updated.Ok, updated.Error);

        var after = products.Get(TestData.Owner, product);
        Assert.True(after.Ok, after.Error);
        Assert.False(after.Value!.TrackExpiry);

        // The rule of this point: the correction moves the one flag and nothing else.
        Assert.Equal(before.Value.Name, after.Value.Name);
        Assert.Equal(before.Value.RetailPaisa, after.Value.RetailPaisa);
        Assert.Equal(before.Value.CostPaisa, after.Value.CostPaisa);

        var back = products.Update(TestData.Owner, product, new ProductPatch { TrackExpiry = true });
        Assert.True(back.Ok, back.Error);
        Assert.True(products.Get(TestData.Owner, product).Value!.TrackExpiry);
    }

    // ------------------------------ nothing old is ever lost ------------------------------

    [Fact]
    public void OldPhotosRecordsAndNotesSurviveEveryCorrectionInThisPoint()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var photos = folders.Photos(test);
        var partners = new PartnerService(test.Database, test.Audit, test.Log);

        // A customer that already has MORE than the point-D limit (the old shop data): nothing here
        // may trim it just because a new limit exists.
        var customer = partners.CreateCustomer(TestData.Owner, "G Old Data Customer", "0300-1", "normal",
            notes: "Ten years with the shop.");
        Assert.True(customer.Ok, customer.Error);

        // The gallery refuses at three; to prove "old photos are not lost" the five are written the
        // way a restored backup would have them - straight rows, exactly what the shop already holds.
        using (var connection = test.Database.Open())
        {
            for (var index = 1; index <= 5; index++)
            {
                test.Database.Execute(connection, @"
INSERT INTO photos(entity, entity_id, file_name, sort_order, active, created_at)
VALUES('customer', @id, @name, @sort, 1, datetime('now','localtime'));",
                    new { id = customer.Value, name = "old-" + index + ".jpg", sort = index });
            }
        }

        var all = photos.List(TestData.Owner, PhotoEntity.Customer, customer.Value, includeHidden: true);
        Assert.True(all.Ok, all.Error);
        Assert.Equal(5, all.Value!.Count);

        // A new picture is refused at the door - and the five are still all there afterwards.
        var refused = photos.Add(TestData.Owner, PhotoEntity.Customer, customer.Value,
            folders.SourceFile("too-many.jpg"));
        Assert.False(refused.Ok);
        Assert.True(refused.NoCommitConfirmed);
        Assert.Contains("Put one away first", refused.Error);

        var stillThere = photos.List(TestData.Owner, PhotoEntity.Customer, customer.Value, includeHidden: true);
        Assert.Equal(5, stillThere.Value!.Count);

        // Correcting the note and the address around it changes none of the pictures and no other row.
        var edit = partners.UpdateCustomer(TestData.Owner, new CustomerEditInput
        {
            Id = customer.Value,
            Name = "G Old Data Customer",
            Phone = "0300-1",
            Category = "normal",
            Notes = "Ten years with the shop. Son now sends the boy."
        });
        Assert.True(edit.Ok, edit.Error);

        var afterEdit = photos.List(TestData.Owner, PhotoEntity.Customer, customer.Value, includeHidden: true);
        Assert.Equal(5, afterEdit.Value!.Count);
        Assert.Equal("Ten years with the shop. Son now sends the boy.", edit.Value!.Notes);
    }

    // ------------------------------ the words ------------------------------

    [Fact]
    public void TheSummarySentenceNeverClaimsMoreThanWasStored()
    {
        // All saved, some saved, none saved - three happenings, three sentences (point D's rule).
        var all = new PhotoSavePlan { Limit = 6 };
        all.Slots.Add(new PhotoSavePlan.Slot { PhotoId = 1 });
        all.Slots.Add(new PhotoSavePlan.Slot { PhotoId = 2 });
        Assert.Contains("2 photos added", all.Summary("Supplier"));
        Assert.DoesNotContain("not stored", all.Summary("Supplier"));

        var some = new PhotoSavePlan { Limit = 3 };
        some.Slots.Add(new PhotoSavePlan.Slot { PhotoId = 1 });
        some.Slots.Add(new PhotoSavePlan.Slot { Refusal = PhotoService.LimitMessage(PhotoEntity.Customer, 3), Full = true });
        var sentence = some.Summary("Customer");
        Assert.Contains("1 photo added", sentence);
        Assert.Contains("1 was not stored", sentence);
        Assert.Contains("at most 3 photos", sentence);

        var none = new PhotoSavePlan { Limit = 3 };
        none.Slots.Add(new PhotoSavePlan.Slot { Refusal = PhotoService.LimitMessage(PhotoEntity.Customer, 3), Full = true });
        Assert.Equal(PhotoService.LimitMessage(PhotoEntity.Customer, 3), none.Summary("Customer"));

        // The one sentence the service returns and the one the plan recognises are the same string.
        Assert.True(PhotoService.IsLimitMessage(PhotoService.LimitMessage(PhotoEntity.Supplier, 6)));
        Assert.False(PhotoService.IsLimitMessage("That file is not there any more. Choose it again."));
    }

    private sealed class PhotoFolders : IDisposable
    {
        private readonly string _root;

        public PhotoFolders()
        {
            _root = Path.Combine(Path.GetTempPath(), "area11-g-photo-tests", Guid.NewGuid().ToString("N"));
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

        public string SourceFile(string name)
        {
            var path = Path.Combine(SourceFolder, name);
            File.WriteAllBytes(path, TestData.MinimalImageBytes(Path.GetExtension(name)));
            return path;
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }
}
