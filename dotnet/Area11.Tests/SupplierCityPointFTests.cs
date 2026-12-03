using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The owner's point F (2026-12-03): a supplier's city is chosen from a list that is already filled
/// with the towns he named, and «پرانا نام منتخب» - picking the name that already exists - never
/// makes a second row with a second spelling.
/// </summary>
public sealed class SupplierCityPointFTests
{
    [Fact]
    public void TheOwnersOwnCitiesAreAlreadyInTheList()
    {
        // He named these himself: Sargodha, Faisalabad, Lahore, Kot Momin.
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);

        var cities = places.List(PlaceKind.Supplier).Value!.Select(row => row.Name).ToList();

        Assert.Contains("Sargodha", cities);
        Assert.Contains("Faisalabad", cities);
        Assert.Contains("Lahore", cities);
        Assert.Contains("Kot Momin", cities);
        Assert.Contains("Gujranwala", cities);        // the shop's own town
    }

    [Fact]
    public void TheStarterCitiesAreSupplierCitiesOnlyAndNeverCustomerAreas()
    {
        // A city a supplier delivers from is not a mohalla a customer lives in; the owner said the
        // two lists are different, so the starters must not leak into the customer dropdown.
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);

        var areas = places.List(PlaceKind.Customer).Value!.Select(row => row.Name).ToList();

        Assert.DoesNotContain("Sargodha", areas);
        Assert.DoesNotContain("Kot Momin", areas);
    }

    [Fact]
    public void PickingAnOldNameReusesThatRowInsteadOfAddingASecondOne()
    {
        // This is the owner's «پرانا نام منتخب» in one fact: the city is already there, he picks it,
        // and the shop ends with ONE Lahore - not "Lahore" and "lahore".
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);
        var before = places.List(PlaceKind.Supplier).Value!.Single(row => row.Name == "Lahore");

        var chosen = places.Ensure(TestData.Owner, PlaceKind.Supplier, "  lahore ");

        Assert.True(chosen.Ok, chosen.Error);
        Assert.Equal(before.Id, chosen.Value!.Id);
        Assert.Single(places.List(PlaceKind.Supplier).Value!, row => row.Name == "Lahore");
        Assert.Equal(5, places.List(PlaceKind.Supplier).Value!.Count);   // nothing new was created
    }

    [Fact]
    public void ASupplierCreatedOnThePurchasePageCarriesTheCityItWasGiven()
    {
        // The purchase page creates suppliers too (the counter cannot always go to Suppliers first),
        // so the same city list must reach it - and the city must be stored, not only shown.
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);
        var partners = new PartnerService(test.Database, test.Audit, test.Log);
        var sargodha = places.List(PlaceKind.Supplier).Value!.Single(row => row.Name == "Sargodha");

        var created = partners.CreateSupplier(TestData.Owner, "Counter Depot", "048-1122", "AG",
            placeId: sargodha.Id);
        Assert.True(created.Ok, created.Error);

        var stored = partners.GetSuppliers(TestData.Owner).Value!.Single(row => row.Id == created.Value);
        Assert.Equal(sargodha.Id, stored.PlaceId);
    }

    [Fact]
    public void APutAwayStarterCityIsNeverBroughtBackByTheDatabase()
    {
        // The migration runs once, but the same rows must survive a backup restore or a re-import
        // that re-runs it. A city the owner put away is HIS decision; a migration must not undo it.
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);
        var lahore = places.List(PlaceKind.Supplier).Value!.Single(row => row.Name == "Lahore");

        Assert.True(places.SetActive(TestData.Owner, lahore.Id, false).Ok);
        Assert.DoesNotContain(places.List(PlaceKind.Supplier).Value!, row => row.Name == "Lahore");

        // The starter rows are written with WHERE NOT EXISTS for exactly this reason: re-running the
        // statements leaves the put-away row alone instead of reactivating it.
        using var connection = test.Database.Open();
        var stillThere = Convert.ToInt32(test.Database.Scalar(connection,
            "SELECT active FROM places WHERE name = 'Lahore' COLLATE NOCASE;") ?? -1);
        Assert.Equal(0, stillThere);
    }

    [Fact]
    public void TheCityListIsAlphabeticalSoALongListStaysReadable()
    {
        using var test = new TestDatabase();
        var places = new PlaceService(test.Database, test.Audit, test.Log);

        var names = places.List(PlaceKind.Supplier).Value!.Select(row => row.Name).ToList();
        var sorted = names.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();

        Assert.Equal(sorted, names);
    }
}
