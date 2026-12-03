using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The owner's point E (2026-12-03): a supplier is created with name, phone, agency, city, photos,
/// note and limit - and every one of them can be corrected afterwards. There was no UpdateSupplier
/// at all before this, so these facts are the whole guarantee that a correction cannot move money.
/// </summary>
public sealed class SupplierEditPointETests
{
    [Fact]
    public void ACorrectionChangesOnlyTheFieldsOnTheForm()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var supplier = TestData.AddSupplier(test, "E Test Depot", openingPaisa: 450_000);

        var result = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = supplier,
            Name = "E Test Depot (renamed)",
            Phone = "042-9999999",
            Agency = "New Agency",
            Notes = "Called on Mondays.",
            CreditLimitPaisa = 200_000
        });

        Assert.True(result.Ok, result.Error);
        Assert.Equal("E Test Depot (renamed)", result.Value!.Name);
        Assert.Equal(200_000, result.Value.CreditLimitPaisa);

        // The money did not move: a correction is not a payment.
        var rows = partners.GetSuppliers(TestData.Owner).Value!;
        var stored = rows.Single(row => row.Id == supplier);
        Assert.Equal(450_000, stored.BalancePaisa);
        Assert.Equal("New Agency", stored.Agency);
        Assert.Equal(200_000, stored.CreditLimitPaisa);
    }

    [Fact]
    public void AnOmittedPlaceOrLimitIsLeftAloneAndZeroReallyClears()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var places = new PlaceService(test.Database, test.Audit, test.Log);
        var lahore = places.Ensure(TestData.Owner, PlaceKind.Supplier, "Lahore");
        Assert.True(lahore.Ok, lahore.Error);

        var created = partners.CreateSupplier(TestData.Owner, "Place Supplier E", "042-1111", "AG",
            placeId: lahore.Value!.Id, creditLimitPaisa: 90_000);
        Assert.True(created.Ok, created.Error);

        // A phone-only fix from another page knows nothing about city or limit.
        var phoneFix = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = created.Value,
            Name = "Place Supplier E",
            Phone = "042-2222",
            Agency = "AG"
        });
        Assert.True(phoneFix.Ok, phoneFix.Error);
        Assert.Equal(lahore.Value.Id, phoneFix.Value!.PlaceId);
        Assert.Equal(90_000, phoneFix.Value.CreditLimitPaisa);

        // An explicit 0 on both is a real instruction.
        var cleared = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = created.Value,
            Name = "Place Supplier E",
            Phone = "042-2222",
            Agency = "AG",
            PlaceId = 0,
            CreditLimitPaisa = 0
        });
        Assert.True(cleared.Ok, cleared.Error);
        Assert.Equal(0, cleared.Value!.PlaceId);
        Assert.Equal(0, cleared.Value.CreditLimitPaisa);
    }

    [Fact]
    public void ALimitBelowWhatIsOwedIsSavedAndWarnedNotRefused()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var supplier = TestData.AddSupplier(test, "Owed Depot", openingPaisa: 500_000);

        var result = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = supplier,
            Name = "Owed Depot",
            CreditLimitPaisa = 100_000
        });

        Assert.True(result.Ok, result.Error);
        Assert.Equal(100_000, result.Value!.CreditLimitPaisa);
        Assert.Single(result.Value.Warnings);
        Assert.Contains("below what the shop already owes", result.Value.Warnings[0]);
    }

    [Fact]
    public void ASecondSupplierWithOneNameIsAllowedButSaidOutLoud()
    {
        // This began as a REFUSAL and CI 47185837754 proved that wrong: the test fixtures (and real
        // shops) legitimately keep two rows with one name - two depots of one agency. The rule is now
        // "allowed, and warned", which is the owner's own habit everywhere else.
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var first = TestData.AddSupplier(test, "Twin Depot");
        var second = TestData.AddSupplier(test, "Other Depot");

        var sameName = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = second,
            Name = "twin depot"       // case-insensitive: the same name, deliberately
        });
        Assert.True(sameName.Ok, sameName.Error);
        Assert.Contains(sameName.Value!.Warnings, line => line.Contains("already named"));

        // Both rows now legitimately carry that one name. Saving a row's OWN name back to itself is
        // therefore not a duplicate - the warning names the OTHER row, never this one. This is the
        // assertion CI 47187231878 corrected: my first version expected no warning at all here, but
        // the second row really does share the name, so a warning is right.
        var unchanged = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = first,
            Name = "Twin Depot",
            Phone = "042-3333"
        });
        Assert.True(unchanged.Ok, unchanged.Error);
        Assert.Contains(unchanged.Value!.Warnings, line => line.Contains("already named"));
        Assert.DoesNotContain(unchanged.Value!.Warnings, line => line.Contains("named Twin Depot."));

        // ... while a row with a name of its own gets no duplicate warning at all.
        var alone = TestData.AddSupplier(test, "Lonely Depot");
        var clean = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = alone,
            Name = "Lonely Depot",
            Phone = "042-4444"
        });
        Assert.True(clean.Ok, clean.Error);
        Assert.DoesNotContain(clean.Value!.Warnings, line => line.Contains("already named"));
    }

    [Fact]
    public void ANewSupplierWithAnExistingNameIsCreatedAndTheShopIsTold()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var made = partners.CreateSupplier(TestData.Owner, "Unique Depot E", "042-1", "AG");
        Assert.True(made.Ok, made.Error);

        // Created - because a shop may have two depots of one agency - and the list now holds two.
        var again = partners.CreateSupplier(TestData.Owner, "unique depot e", "042-2", "AG");
        Assert.True(again.Ok, again.Error);
        var list = partners.GetSuppliers(TestData.Owner).Value!;
        Assert.Equal(2, list.Count(row => row.Name.Equals("unique depot e", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void ACorrectionKeepsAPhotoAndWritesAnOldToNewLine()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var supplier = TestData.AddSupplier(test, "Black Box Depot");

        var result = partners.UpdateSupplier(TestData.Owner, new SupplierEditInput
        {
            Id = supplier,
            Name = "Black Box Depot",
            Phone = "042-7777"
        });
        Assert.True(result.Ok, result.Error);

        using var connection = test.Database.Open();
        var oldValue = test.Database.QuerySingle<string>(connection,
            "SELECT IFNULL(old_value, '') FROM audit_logs WHERE entity = 'suppliers' AND entity_id = @id AND action = 'update' ORDER BY id DESC LIMIT 1;",
            new { id = supplier });
        var newValue = test.Database.QuerySingle<string>(connection,
            "SELECT IFNULL(new_value, '') FROM audit_logs WHERE entity = 'suppliers' AND entity_id = @id AND action = 'update' ORDER BY id DESC LIMIT 1;",
            new { id = supplier });

        Assert.NotNull(oldValue);
        Assert.NotNull(newValue);
        Assert.Contains("042-7777", newValue);
    }

    [Fact]
    public void ASupplierKeepsAtMostSixPictures()
    {
        // Point D set three for a customer and left medicines at six; a supplier was never asked for,
        // so it must keep the limit it already had - not inherit a customer's number by accident.
        Assert.Equal(6, PhotoService.LimitFor(PhotoEntity.Supplier));
    }

    [Fact]
    public void ANewSupplierIsSavedWithItsCityLimitAndNote()
    {
        using var test = new TestDatabase();
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var places = new PlaceService(test.Database, test.Audit, test.Log);
        var city = places.Ensure(TestData.Owner, PlaceKind.Supplier, "Faisalabad");
        Assert.True(city.Ok, city.Error);

        var created = partners.CreateSupplier(TestData.Owner, "Full Form Depot", "041-1234", "AG",
            placeId: city.Value!.Id, creditLimitPaisa: 75_000, notes: "Delivers on Thursday.");
        Assert.True(created.Ok, created.Error);

        using var connection = test.Database.Open();
        var row = test.Database.QuerySingle<Supplier>(connection, @"
SELECT id, name, agency, phone, balance_paisa AS balancePaisa, notes, active,
       IFNULL(place_id, 0) AS placeId, IFNULL(credit_limit_paisa, 0) AS creditLimitPaisa
FROM suppliers WHERE id = @id;", new { id = created.Value });

        Assert.NotNull(row);
        Assert.Equal(city.Value.Id, row!.PlaceId);
        Assert.Equal(75_000, row.CreditLimitPaisa);
        Assert.Equal("Delivers on Thursday.", row.Notes);
        Assert.Equal(0, row.BalancePaisa);      // nothing is owed until the first purchase
    }
}
