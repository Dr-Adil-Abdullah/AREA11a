using System.IO;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The owner's point D (2026-12-03): a customer's place comes from a shared list, a name can be added
/// on the spot without ever being doubled, the credit limit is saved with a warning rather than
/// refused, and a customer keeps at most three pictures - with anything already stored left alone.
/// </summary>
public sealed class CustomerPlacePointDTests
{
    // ------------------------------ the place list: reuse, never double ------------------------------

    [Fact]
    public void ANameAddedTwiceIsTheSamePlace()
    {
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);

        var first = places.Ensure(TestData.Owner, PlaceKind.Customer, "Model Town");
        Assert.True(first.Ok, first.Error);

        // Different case and a stray double space: still one place, and the SAME id comes back.
        var second = places.Ensure(TestData.Owner, PlaceKind.Customer, "  model   town ");
        Assert.True(second.Ok, second.Error);
        Assert.Equal(first.Value!.Id, second.Value!.Id);

        var list = places.List(PlaceKind.Customer);
        Assert.True(list.Ok, list.Error);
        Assert.Single(list.Value!.Where(row => string.Equals(row.Name, "Model Town", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void ACustomerListDoesNotShowSupplierCitiesAndTheOtherWayRound()
    {
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);

        Assert.True(places.Ensure(TestData.Owner, PlaceKind.Customer, "Satellite Town").Ok);
        Assert.True(places.Ensure(TestData.Owner, PlaceKind.Supplier, "Sargodha").Ok);

        var customerList = places.List(PlaceKind.Customer).Value!;
        var supplierList = places.List(PlaceKind.Supplier).Value!;

        Assert.Contains(customerList, row => row.Name == "Satellite Town");
        Assert.DoesNotContain(customerList, row => row.Name == "Sargodha");
        Assert.Contains(supplierList, row => row.Name == "Sargodha");
        Assert.DoesNotContain(supplierList, row => row.Name == "Satellite Town");
    }

    [Fact]
    public void ANameFromTheOtherListIsOfferedToBothInsteadOfBeingDoubled()
    {
        // The owner's «پرانا نام منتخب»: pick the old name. A city already known as a supplier city
        // becomes available to customer areas as the SAME row - one name, one id, two lists.
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);

        var supplierFirst = places.Ensure(TestData.Owner, PlaceKind.Supplier, "Lahore");
        Assert.True(supplierFirst.Ok, supplierFirst.Error);

        var customerSecond = places.Ensure(TestData.Owner, PlaceKind.Customer, "Lahore");
        Assert.True(customerSecond.Ok, customerSecond.Error);

        Assert.Equal(supplierFirst.Value!.Id, customerSecond.Value!.Id);
        Assert.Contains(places.List(PlaceKind.Customer).Value!, row => row.Name == "Lahore");
        Assert.Contains(places.List(PlaceKind.Supplier).Value!, row => row.Name == "Lahore");
    }

    [Fact]
    public void APutAwayNameIsBroughtBackInsteadOfCreatedAgain()
    {
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);

        var created = places.Ensure(TestData.Owner, PlaceKind.Customer, "Kot Momin");
        Assert.True(created.Ok, created.Error);

        Assert.True(places.SetActive(TestData.Owner, created.Value!.Id, false).Ok);
        Assert.DoesNotContain(places.List(PlaceKind.Customer).Value!, row => row.Name == "Kot Momin");

        var again = places.Ensure(TestData.Owner, PlaceKind.Customer, "Kot Momin");
        Assert.True(again.Ok, again.Error);
        Assert.Equal(created.Value.Id, again.Value!.Id);
        Assert.Contains(places.List(PlaceKind.Customer).Value!, row => row.Name == "Kot Momin");
    }

    [Fact]
    public void APlaceInUseCannotBePutAwayAndNothingIsDeleted()
    {
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);
        var partners = new PartnerService(test.Database, test.Audit, test.Log);

        var place = places.Ensure(TestData.Owner, PlaceKind.Customer, "Gujranwala Cantt");
        Assert.True(place.Ok, place.Error);

        var customer = partners.CreateCustomer(TestData.Owner, "Test Customer D", null, "normal",
            placeId: place.Value!.Id);
        Assert.True(customer.Ok, customer.Error);

        var refused = places.SetActive(TestData.Owner, place.Value.Id, false);
        Assert.False(refused.Ok);
        Assert.Contains("still written on", refused.Error);

        // The list still shows the name - nothing was deleted.
        Assert.Contains(places.List(PlaceKind.Customer).Value!, row => row.Name == "Gujranwala Cantt");
    }

    [Fact]
    public void ATooShortNameIsRefusedInPlainWords()
    {
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);

        var refused = places.Ensure(TestData.Owner, PlaceKind.Customer, " a ");
        Assert.False(refused.Ok);
        Assert.Contains("at least two letters", refused.Error);
    }

    // ------------------------------ the customer keeps its place ------------------------------

    [Fact]
    public void ANewCustomerIsSavedWithItsPlaceAndTheListShowsTheName()
    {
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var ledger = new CustomerLedgerService(test.Database, test.Audit, test.Settings,
                new PermissionService(test.Database, test.Log, test.Audit), test.Log);

        var place = places.Ensure(TestData.Owner, PlaceKind.Customer, "Peoples Colony");
        var created = partners.CreateCustomer(TestData.Owner, "Place Test Customer", "0300-1112223", "normal",
            placeId: place.Value!.Id);
        Assert.True(created.Ok, created.Error);

        var row = ledger.List(TestData.Owner).Value!.Single(item => item.Id == created.Value);
        Assert.Equal(place.Value.Id, row.PlaceId);
        Assert.Equal("Peoples Colony", row.PlaceText);
    }

    [Fact]
    public void ACustomerSavedWithoutAPlaceSaysSoAndNeverGuesses()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var ledger = new CustomerLedgerService(test.Database, test.Audit, test.Settings,
                new PermissionService(test.Database, test.Log, test.Audit), test.Log);

        var created = partners.CreateCustomer(TestData.Owner, "No Place Customer", null, "normal");
        Assert.True(created.Ok, created.Error);

        var row = ledger.List(TestData.Owner).Value!.Single(item => item.Id == created.Value);
        Assert.Equal(0, row.PlaceId);
        Assert.Equal(PlaceWords.NotSet, row.PlaceText);
    }

    [Fact]
    public void AnEditThatDoesNotMentionThePlaceLeavesItAlone()
    {
        // A phone fix from another page must never wipe the area: only a place the caller actually
        // sends (including 0 for "no place") changes it.
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var ledger = new CustomerLedgerService(test.Database, test.Audit, test.Settings,
                new PermissionService(test.Database, test.Log, test.Audit), test.Log);

        var place = places.Ensure(TestData.Owner, PlaceKind.Customer, "Satellite Town");
        var created = partners.CreateCustomer(TestData.Owner, "Keep My Place", "0300-2223334", "normal",
            placeId: place.Value!.Id);
        Assert.True(created.Ok, created.Error);

        var edited = partners.UpdateCustomer(TestData.Owner, new CustomerEditInput
        {
            Id = created.Value,
            Name = "Keep My Place",
            Phone = "0300-9998887",
            Category = "normal",
            PlaceId = null          // the older caller's behaviour: leave it alone
        });
        Assert.True(edited.Ok, edited.Error);

        var row = ledger.List(TestData.Owner).Value!.Single(item => item.Id == created.Value);
        Assert.Equal(place.Value.Id, row.PlaceId);
        Assert.Equal("Satellite Town", row.PlaceText);

        // ... and an explicit 0 really clears it.
        var cleared = partners.UpdateCustomer(TestData.Owner, new CustomerEditInput
        {
            Id = created.Value,
            Name = "Keep My Place",
            Phone = "0300-9998887",
            Category = "normal",
            PlaceId = 0
        });
        Assert.True(cleared.Ok, cleared.Error);
        Assert.Equal(PlaceWords.NotSet,
            ledger.List(TestData.Owner).Value!.Single(item => item.Id == created.Value).PlaceText);
    }

    // ------------------------------ the limit: warn, never refuse ------------------------------

    [Fact]
    public void ZeroLimitBlocksNewCreditAndWarnsWhenUdhaarAlreadyExists()
    {
        Assert.Null(CreditLimitWords.BelowUdhaar(creditLimitPaisa: 0, balancePaisa: 0));
        Assert.Null(CreditLimitWords.BelowUdhaar(creditLimitPaisa: 600_000, balancePaisa: 500_000));

        var zeroLimit = CreditLimitWords.BelowUdhaar(creditLimitPaisa: 0, balancePaisa: 500_000);
        Assert.NotNull(zeroLimit);
        Assert.Contains("saved as typed", zeroLimit);
        Assert.Contains("still enforce it", zeroLimit);

        var belowLimit = CreditLimitWords.BelowUdhaar(creditLimitPaisa: 100_000, balancePaisa: 500_000);
        Assert.NotNull(belowLimit);
        Assert.Contains("saved as typed", belowLimit);
        Assert.Contains("still enforce it", belowLimit);
    }

    [Fact]
    public void ANewCustomerKeepsTheLimitItWasGiven()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var ledger = new CustomerLedgerService(test.Database, test.Audit, test.Settings,
                new PermissionService(test.Database, test.Log, test.Audit), test.Log);

        var created = partners.CreateCustomer(TestData.Owner, "Limit Customer", null, "normal",
            creditLimitPaisa: 250_000);
        Assert.True(created.Ok, created.Error);

        var row = ledger.List(TestData.Owner).Value!.Single(item => item.Id == created.Value);
        Assert.Equal(250_000, row.CreditLimitPaisa);
    }

    [Fact]
    public void ANewCustomerIsSavedWithTheNoteTheOwnerTyped()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);

        var created = partners.CreateCustomer(TestData.Owner, "Note Customer", null, "normal",
            notes: "Brother of the shop next door.");
        Assert.True(created.Ok, created.Error);

        var stored = test.Database.QuerySingle<string>(test.Database.Open(),
            "SELECT notes FROM customers WHERE id = @id;", new { id = created.Value });
        Assert.Equal("Brother of the shop next door.", stored);
    }

    // ------------------------------ three pictures for a customer ------------------------------

    [Fact]
    public void ACustomerStopsAtThreePictures()
    {
        using var test = new TestDatabase();
        using var folders = new PhotoFolders();
        var photos = folders.Photos(test);
        var partners = new PartnerService(test.Database, test.Audit, test.Log);

        var customer = partners.CreateCustomer(TestData.Owner, "Photo Customer", null, "normal");
        Assert.True(customer.Ok, customer.Error);

        for (var index = 1; index <= Places.Three; index++)
        {
            var added = photos.Add(TestData.Owner, PhotoEntity.Customer, customer.Value,
                folders.SourceFile("customer-" + index + ".jpg"));
            Assert.True(added.Ok, added.Error);
        }

        var fourth = photos.Add(TestData.Owner, PhotoEntity.Customer, customer.Value,
            folders.SourceFile("customer-4.jpg"));
        Assert.False(fourth.Ok);
        Assert.Contains("already has 3 photos", fourth.Error);
        Assert.Equal(3, Directory.GetFiles(folders.PhotoFolder).Length);
    }

    [Fact]
    public void AMedicineStillKeepsSixAndTheLimitRuleIsTheSameOnePlace()
    {
        // Point D must not quietly change the medicine limit: only a customer is three.
        Assert.Equal(6, PhotoService.LimitFor(PhotoEntity.Product));
        Assert.Equal(3, PhotoService.LimitFor(PhotoEntity.Customer));
        Assert.Equal(6, PhotoService.MaxPerRecord);
        Assert.Equal(3, PlaceLimits.CustomerPhotos);
    }

    /// <summary>The number three lives in Core; the test reads it from there, not from a literal.</summary>
    private static class Places
    {
        public const int Three = PlaceLimits.CustomerPhotos;
    }

    /// <summary>A throwaway photo folder, because the shop's real one must never be touched by a test.</summary>
    private sealed class PhotoFolders : IDisposable
    {
        private readonly string _root;

        public PhotoFolders()
        {
            _root = Path.Combine(Path.GetTempPath(), "area11-d-photo-tests", Guid.NewGuid().ToString("N"));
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
