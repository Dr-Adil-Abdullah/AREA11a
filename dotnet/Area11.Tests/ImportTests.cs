using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Excel / CSV import, export and bulk price change (F-37, Spec 24). The promises:
///
///   • a file is **read before it is written**: the preview lists every line and writes nothing;
///   • **one bad line means nothing is written** - a half-imported stock list cannot be explained;
///   • importing the same file twice adds nothing - a duplicate is skipped, never overwritten;
///   • opening stock arrives as a **real batch with an expiry** and a movement, so the shelf, the
///     expiry screen and the ledger agree;
///   • opening **udhaar** is part of the khata's maths, so "Books match" is true on day one;
///   • a price change never writes a retail price below cost.
///
/// The reader is tested on the four things Excel actually does: a BOM, CRLF, quotes around a value
/// with a comma or a line break, and a last line with no ending.
/// </summary>
public sealed class ImportTests
{
    // ============================== the reader ==============================

    [Fact]
    public void TheReader_SplitsQuotedCommasQuotesAndLineBreaks()
    {
        var rows = CsvReader.Parse("a,b\r\n\"with, comma\",\"say \"\"hi\"\"\"\r\n\"two\r\nlines\",end\r\n");

        Assert.Equal(3, rows.Count);
        Assert.Equal(new[] { "a", "b" }, rows[0]);
        Assert.Equal(new[] { "with, comma", "say \"hi\"" }, rows[1]);
        Assert.Equal("two\r\nlines", rows[2][0]);
        Assert.Equal("end", rows[2][1]);
    }

    [Fact]
    public void TheReader_DropsTheBomAndBlankLines()
    {
        // Excel writes a byte-order mark; left in place the first heading is "\uFEFFName" and every
        // row is then skipped as "no name".
        var rows = CsvReader.Parse("\uFEFFName,Retail\r\n\r\nPanadol,120\r\n\r\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal("Name", rows[0][0]);
        Assert.Equal("Panadol", rows[1][0]);
    }

    [Fact]
    public void TheHeader_IsFoundByNameNotByPosition()
    {
        var map = CsvReader.HeaderMap(new[] { "  Retail (Rs) ", "NAME", "Opening Qty" });

        Assert.Equal(1, map["name"]);
        Assert.Equal(0, map["retail"]);
        Assert.Equal(2, map["openingqty"]);
    }

    [Fact]
    public void TheTemplate_HasTheHeadingsTheImporterLooksFor()
    {
        var template = ImportService.Template("Products");
        var rows = CsvReader.Parse(template);

        Assert.Single(rows);
        Assert.Equal(ImportService.ProductColumns.Length, rows[0].Count);
        Assert.Contains("Name", rows[0]);
        Assert.Contains("Retail", rows[0]);
        Assert.Contains("Opening qty", rows[0]);
        Assert.Contains("Expiry", rows[0]);
    }

    [Fact]
    public void PartnerAndPlaceCsvTemplates_DeclareThePortableColumns()
    {
        Assert.Equal(ImportService.CustomerColumns,
            CsvReader.Parse(ImportService.Template("Customers"))[0].ToArray());
        Assert.Equal(ImportService.SupplierColumns,
            CsvReader.Parse(ImportService.Template("Suppliers"))[0].ToArray());
        Assert.Equal(ImportService.PlaceColumns,
            CsvReader.Parse(ImportService.Template("Places"))[0].ToArray());
    }

    // ============================ product import ============================

    [Fact]
    public void ThePreview_WritesNothingAndSaysWhatWouldHappen()
    {
        using var test = new TestDatabase();

        var preview = Imports(test).PreviewProducts(TestData.Owner,
            "Name,Retail,Cost,Opening qty,Expiry\r\n" +
            "Panadol 500mg,120,90,100,2027-06-30\r\n" +
            "Panadol 500mg,120,90,0,\r\n" +          // the same medicine twice in one file
            "Brufen 400mg,not a number,90,0,\r\n");  // a broken amount

        Assert.Equal(1, preview.ReadyCount);
        Assert.Equal(1, preview.SkippedCount);
        Assert.Equal(1, preview.ErrorCount);
        Assert.False(preview.CanApply);              // one error stops the whole file

        // Nothing reached the shop.
        Assert.Equal(0L, Count(test, "products"));
        Assert.Equal(0L, Count(test, "batches"));
    }

    [Fact]
    public void AGoodFile_BecomesMedicinesWithRealOpeningStock()
    {
        using var test = new TestDatabase();

        var preview = Imports(test).PreviewProducts(TestData.Owner,
            "Name,Generic,Retail,Cost,Reorder level,Rack,Opening qty,Batch no,Expiry\r\n" +
            "Panadol 500mg,Paracetamol,120,90,10,A-1,100,B-77,2027-06-30\r\n" +
            "Brufen 400mg,Ibuprofen,150,110,5,A-2,0,,\r\n");

        Assert.True(preview.CanApply, preview.SummaryText);

        var imported = Imports(test).ApplyProducts(TestData.Owner, preview);

        Assert.True(imported.Ok, imported.Error);
        Assert.NotNull(imported.Value);
        Assert.Equal(2, imported.Value!.Added);
        Assert.Equal(1, imported.Value.Batches);
        Assert.Equal(100d, imported.Value.StockBase);

        Assert.Equal(2L, Count(test, "products"));
        Assert.Equal(1L, Count(test, "batches"));

        // The opening stock is a batch the expiry screen can see, at the cost from the file.
        Assert.Equal("B-77", Scalar(test, "SELECT batch_no FROM batches;")?.ToString());
        Assert.Equal("2027-06-30", Scalar(test, "SELECT expiry_date FROM batches;")?.ToString());
        Assert.Equal(100d, Convert.ToDouble(Scalar(test, "SELECT qty_base FROM batches;")));
        Assert.Equal(9000L, Convert.ToInt64(Scalar(test, "SELECT cost_paisa FROM batches;")));

        // And a movement, so the stock ledger can say where the goods came from.
        Assert.Equal(1L, Count(test, "stock_movements WHERE type = 'import'"));

        // Money was typed in rupees and stored in paisa, never as a floating number.
        Assert.Equal(12000L, Convert.ToInt64(Scalar(test,
            "SELECT retail_paisa FROM products WHERE name = 'Panadol 500mg';")));
    }

    [Fact]
    public void ProductImport_RequiresAnActiveManagedUnit_AndRechecksAtApply()
    {
        using var test = new TestDatabase();
        var imports = Imports(test);
        var unknown = imports.PreviewProducts(TestData.Owner,
            "Name,Base unit,Retail,Cost\r\nUnknown unit medicine,not-a-unit,120,90\r\n");
        Assert.Equal(1, unknown.ErrorCount);
        Assert.Contains("active managed list", unknown.Rows[0].Message);
        Assert.Equal(0L, Count(test, "products"));

        var products = new ProductService(test.Database, test.Audit, test.Log);
        var unit = products.AddUnit(TestData.Owner, "vial").Value;
        var preview = imports.PreviewProducts(TestData.Owner,
            "Name,Base unit,Retail,Cost\r\nVial import,  VIAL  ,120,90\r\n");
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(products.SetUnitActive(TestData.Owner, unit, false).Ok);
        var stale = imports.ApplyProducts(TestData.Owner, preview);
        Assert.False(stale.Ok);
        Assert.Equal(0L, Count(test, "products"));

        Assert.True(products.SetUnitActive(TestData.Owner, unit, true).Ok);
        var applied = imports.ApplyProducts(TestData.Owner, preview);
        Assert.True(applied.Ok, applied.Error);
        Assert.Equal("vial", Scalar(test, "SELECT base_unit FROM products WHERE name = 'Vial import';"));
    }

    [Fact]
    public void ASecondImportOfTheSameFile_AddsNothing()
    {
        using var test = new TestDatabase();

        var csv = "Name,Retail,Cost\r\nPanadol 500mg,120,90\r\n";
        var imports = Imports(test);

        var first = imports.ApplyProducts(TestData.Owner, imports.PreviewProducts(TestData.Owner, csv));
        Assert.True(first.Ok, first.Error);

        var second = imports.PreviewProducts(TestData.Owner, csv);

        Assert.Equal(0, second.ReadyCount);
        Assert.Equal(1, second.SkippedCount);
        Assert.False(second.CanApply);           // nothing to do
        Assert.Equal(1L, Count(test, "products"));
    }

    [Fact]
    public void OpeningStockWithoutAnExpiry_IsAnError()
    {
        using var test = new TestDatabase();

        var preview = Imports(test).PreviewProducts(TestData.Owner, "Name,Retail,Cost,Opening qty\r\nPanadol 500mg,120,90,50\r\n");

        Assert.Equal(1, preview.ErrorCount);
        Assert.Contains("expiry", preview.Rows[0].Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RetailBelowCost_IsRefusedAtThePreview()
    {
        using var test = new TestDatabase();

        var preview = Imports(test).PreviewProducts(TestData.Owner, "Name,Retail,Cost\r\nPanadol 500mg,80,90\r\n");

        Assert.Equal(1, preview.ErrorCount);
        Assert.Contains("below cost", preview.Rows[0].Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ACashierCannotImport()
    {
        using var test = new TestDatabase();

        var imports = Imports(test);
        var preview = imports.PreviewProducts(TestData.Owner, "Name,Retail,Cost\r\nPanadol 500mg,120,90\r\n");

        Assert.True(preview.CanApply);

        var imported = imports.ApplyProducts(TestData.Cashier(test), preview);

        Assert.False(imported.Ok);
        Assert.Equal(0L, Count(test, "products"));
    }

    // =========================== customers & udhaar ===========================

    [Fact]
    public void ImportedUdhaar_IsPartOfTheKhataSoTheBooksStillMatch()
    {
        using var test = new TestDatabase();

        var imports = Imports(test);

        var preview = imports.PreviewCustomers(TestData.Owner,
            "Name,Phone,Category,Opening udhaar,Credit limit\r\n" +
            "Ali Raza,0300-1234567,VIP,5000,10000\r\n" +
            "Sara Khan,,normal,0,\r\n");

        Assert.True(preview.CanApply, preview.SummaryText);

        var imported = imports.ApplyCustomers(TestData.Owner, preview);
        Assert.True(imported.Ok, imported.Error);
        Assert.Equal(2, imported.Value!.Added);

        var page = TestData.Ledger(test).Page(TestData.Owner, CustomerId(test, "Ali Raza"));

        Assert.True(page.Ok, page.Error);

        // The opening is the first line of the khata, and it is counted - not a note beside it.
        Assert.Equal(500000L, page.Value!.StoredPaisa);
        Assert.Equal(500000L, page.Value.ExpectedPaisa);
        Assert.True(page.Value.BooksMatch, page.Value.BooksLabel);

        var opening = page.Value.Lines[0];
        Assert.Equal("opening", opening.Kind);
        Assert.Equal("Opening balance", opening.KindLabel);
        Assert.Equal(500000L, opening.DebitPaisa);

        // The udhaar page must not turn red for carried-in money: it has no bill date, so it is
        // counted beside the age columns instead of being aged as if it were 90 days old.
        var report = TestData.Recovery(test).Report(TestData.Owner);
        Assert.True(report.Ok, report.Error);

        var row = report.Value!.Rows.Single(entry => entry.Name == "Ali Raza");
        Assert.True(row.BooksMatch);
        Assert.Equal(500000L, row.OpeningPaisa);
        Assert.True(row.HasOpening);

        // The four age columns stay empty on purpose - carried-in money has no bill date to age -
        // and the row's own maths (aged + carried in = stored khata) is what keeps the page honest.
        Assert.Equal(0L, row.BucketsTotalPaisa);
        Assert.Equal(0L, row.OverduePaisa);
        Assert.Equal(500000L, row.BalancePaisa);
        Assert.Equal(500000L, report.Value.OpeningTotalPaisa);
        Assert.True(report.Value.BooksMatch);
    }

    [Theory]
    [InlineData("product.generic", "", "brand", "rack", "pack")]
    [InlineData("product.brand", "salt", "", "rack", "pack")]
    [InlineData("product.rack", "salt", "brand", "", "pack")]
    [InlineData("product.pack", "salt", "brand", "rack", "")]
    public void ProductTextPolicyIsRecheckedBeforeImport(string key, string generic, string brand, string rack, string pack)
    {
        using var test = new TestDatabase();
        var policy = new NativeFieldPolicyService(test.Database, test.Audit, test.Log);
        Assert.True(policy.EnsureDefaults().Ok);
        var field = policy.List(TestData.Owner).Value!.Single(item => item.FieldKey == key);
        var imports = Imports(test);
        var csv = "Name,Generic,Brand,Rack,Pack,Cost,Retail\r\nTest medicine," + generic + "," + brand + "," + rack + "," + pack + ",0,0\r\n";
        var preview = imports.PreviewProducts(TestData.Owner, csv);
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(policy.SetRequired(TestData.Owner, field.Id, true, false).Ok);
        Assert.False(imports.ApplyProducts(TestData.Owner, preview).Ok);
        Assert.Equal(0L, Count(test, "products"));
        Assert.False(imports.PreviewProducts(TestData.Owner, csv).CanApply);
    }

    [Theory]
    [InlineData(CustomFieldEntity.Customer)]
    [InlineData(CustomFieldEntity.Supplier)]
    public void PartnerCsvCannotBypassNewRequiredCustomFieldAfterPreview(string entity)
    {
        using var test = new TestDatabase();
        var imports = Imports(test);
        var csv = entity == CustomFieldEntity.Customer
            ? "Name,Opening udhaar\r\nNew person,0\r\n"
            : "Name,Opening payable\r\nNew person,0\r\n";
        var preview = entity == CustomFieldEntity.Customer ? imports.PreviewCustomers(TestData.Owner, csv) : imports.PreviewSuppliers(TestData.Owner, csv);
        Assert.True(preview.CanApply, preview.SummaryText);
        var fields = new CustomFieldService(test.Database, test.Audit, TestData.Permissions(test), test.Log);
        Assert.True(fields.Add(TestData.Owner, entity, "Licence number", CustomFieldType.Text, null, true).Ok);
        var result = entity == CustomFieldEntity.Customer
            ? imports.ApplyCustomers(TestData.Owner, preview) : imports.ApplySuppliers(TestData.Owner, preview);
        Assert.False(result.Ok);
        Assert.Contains("Licence number", result.Error);
        Assert.Equal(0L, Count(test, entity == CustomFieldEntity.Customer ? "customers" : "suppliers"));
        var newPreview = entity == CustomFieldEntity.Customer ? imports.PreviewCustomers(TestData.Owner, csv) : imports.PreviewSuppliers(TestData.Owner, csv);
        Assert.False(newPreview.CanApply);
    }

    [Fact]
    public void ProductCsvCannotBypassNewRequiredCustomFieldAfterPreview()
    {
        using var test = new TestDatabase();
        var imports = Imports(test);
        const string csv = "Name,Cost,Retail\r\nNew medicine,0,0\r\n";
        var preview = imports.PreviewProducts(TestData.Owner, csv);
        Assert.True(preview.CanApply, preview.SummaryText);
        var fields = new CustomFieldService(test.Database, test.Audit, TestData.Permissions(test), test.Log);
        Assert.True(fields.Add(TestData.Owner, CustomFieldEntity.Product, "Licence number", CustomFieldType.Text, null, true).Ok);
        var result = imports.ApplyProducts(TestData.Owner, preview);
        Assert.False(result.Ok);
        Assert.Contains("Licence number", result.Error);
        Assert.Equal(0L, Count(test, "products"));
        Assert.False(imports.PreviewProducts(TestData.Owner, csv).CanApply);
    }

    [Fact]
    public void CustomerPhonePolicyIsCheckedAtPreviewAndAgainAtImport()
    {
        using var test = new TestDatabase();
        var policy = new NativeFieldPolicyService(test.Database, test.Audit, test.Log);
        Assert.True(policy.EnsureDefaults().Ok);
        var phone = policy.List(TestData.Owner).Value!.Single(field => field.FieldKey == "customer.phone");
        var imports = Imports(test);
        const string csv = "Name,Phone,Opening udhaar\r\nWithout Phone,,100\r\n";
        var preview = imports.PreviewCustomers(TestData.Owner, csv);
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(policy.SetRequired(TestData.Owner, phone.Id, true, false).Ok);
        Assert.False(imports.ApplyCustomers(TestData.Owner, preview).Ok);
        Assert.Equal(0L, Count(test, "customers"));
        var again = imports.PreviewCustomers(TestData.Owner, csv);
        Assert.False(again.CanApply);
        Assert.Contains(again.Rows, row => row.Message.Contains("phone"));
    }

    [Fact]
    public void APhoneThatAlreadyHasAKhata_IsSkipped()
    {
        using var test = new TestDatabase();

        TestData.AddCustomer(test, name: "Ali Raza", phone: "0300-1234567");

        var preview = Imports(test).PreviewCustomers(TestData.Owner,
            "Name,Phone\r\nAli Raza,0300-1234567\r\nSara Khan,0321-9999999\r\n");

        Assert.Equal(1, preview.ReadyCount);
        Assert.Equal(1, preview.SkippedCount);
        Assert.Contains("0300-1234567", preview.Rows[0].Message);
    }

    [Fact]
    public void PartnerAndPlacesCsv_RoundTripContactsAndResolveLinksOnlyByExternalId()
    {
        using var source = new TestDatabase();
        using var destination = new TestDatabase();

        var places = new PlaceService(source.Database, source.Audit, source.Log);
        var area = places.Ensure(TestData.Owner, PlaceKind.Customer, "Satellite Town").Value!;
        var city = places.Ensure(TestData.Owner, PlaceKind.Supplier, "Lahore").Value!;
        var customerId = TestData.AddCustomer(source, name: "Portable Customer");
        var supplierId = TestData.AddSupplier(source, name: "Portable Supplier");
        source.Database.Tx(connection =>
        {
            source.Database.Execute(connection, @"
UPDATE customers SET phone2 = @phone2, address = @address, place_id = @placeId WHERE id = @id;",
                new { id = customerId, phone2 = "0321-7654321", address = "House 7, Street 2\nGujranwala", placeId = area.Id });
            source.Database.Execute(connection, @"
UPDATE suppliers SET address = @address, place_id = @placeId WHERE id = @id;",
                new { id = supplierId, address = "Warehouse 4, Lahore", placeId = city.Id });
        });

        var sourceImports = Imports(source);
        var targetImports = Imports(destination);
        var placesCsv = sourceImports.ExportPlaces(TestData.Owner);
        var customersCsv = sourceImports.ExportCustomers(TestData.Owner);
        var suppliersCsv = sourceImports.ExportSuppliers(TestData.Owner);
        Assert.True(placesCsv.Ok, placesCsv.Error);
        Assert.True(customersCsv.Ok, customersCsv.Error);
        Assert.True(suppliersCsv.Ok, suppliersCsv.Error);
        Assert.Contains("External ID,Name,Type", placesCsv.Value);
        Assert.Contains("Phone 2", customersCsv.Value);
        Assert.Contains("Address", customersCsv.Value);
        Assert.Contains("Place External ID", customersCsv.Value);
        Assert.Contains("Address", suppliersCsv.Value);
        Assert.Contains("Place External ID", suppliersCsv.Value);

        var placesPreview = targetImports.PreviewPlaces(TestData.Owner, placesCsv.Value!);
        Assert.True(placesPreview.CanApply, placesPreview.SummaryText);
        Assert.Equal(1, placesPreview.ReadyCount);
        Assert.Equal(5, placesPreview.SkippedCount); // the five starter cities already have the same portable IDs
        Assert.True(targetImports.ApplyPlaces(TestData.Owner, placesPreview).Ok);

        // A place's readable name in the link column is not a match, even when that name is in the Catalog.
        var nameInsteadOfId = targetImports.PreviewCustomers(TestData.Owner,
            "Name,Phone,Phone 2,Address,Place External ID,Category,Opening udhaar,Credit limit\r\n" +
            "Name-only customer,0300-7770001,,Flat 2,Satellite Town,normal,0,0\r\n");
        Assert.False(nameInsteadOfId.CanApply);
        Assert.Contains(nameInsteadOfId.Rows, row => row.IsError && row.Message.Contains("External ID"));
        var supplierNameInsteadOfId = targetImports.PreviewSuppliers(TestData.Owner,
            "Name,Phone,Agency,Address,Place External ID,Opening payable\r\n" +
            "Name-only supplier,042-7770001,Depot,Main Road,Lahore,0\r\n");
        Assert.False(supplierNameInsteadOfId.CanApply);
        Assert.Contains(supplierNameInsteadOfId.Rows, row => row.IsError && row.Message.Contains("External ID"));

        var customerPreview = targetImports.PreviewCustomers(TestData.Owner, customersCsv.Value!);
        Assert.True(customerPreview.CanApply, customerPreview.SummaryText);
        Assert.True(targetImports.ApplyCustomers(TestData.Owner, customerPreview).Ok);
        var supplierPreview = targetImports.PreviewSuppliers(TestData.Owner, suppliersCsv.Value!);
        Assert.True(supplierPreview.CanApply, supplierPreview.SummaryText);
        Assert.True(targetImports.ApplySuppliers(TestData.Owner, supplierPreview).Ok);

        Assert.Equal("0321-7654321", Scalar(destination,
            "SELECT phone2 FROM customers WHERE name = 'Portable Customer';")?.ToString());
        Assert.Equal("House 7, Street 2\nGujranwala", Scalar(destination,
            "SELECT address FROM customers WHERE name = 'Portable Customer';")?.ToString());
        Assert.Equal("Warehouse 4, Lahore", Scalar(destination,
            "SELECT address FROM suppliers WHERE name = 'Portable Supplier';")?.ToString());
        var customerPlaceId = Convert.ToInt32(Scalar(destination,
            "SELECT place_id FROM customers WHERE name = 'Portable Customer';"));
        var supplierPlaceId = Convert.ToInt32(Scalar(destination,
            "SELECT place_id FROM suppliers WHERE name = 'Portable Supplier';"));
        Assert.Equal(area.ExternalId, Scalar(destination,
            "SELECT external_id FROM places WHERE id = " + customerPlaceId + ";")?.ToString());
        Assert.Equal(city.ExternalId, Scalar(destination,
            "SELECT external_id FROM places WHERE id = " + supplierPlaceId + ";")?.ToString());
    }

    [Fact]
    public void PartnerCsvApply_RechecksThePlaceExternalIdAfterPreview()
    {
        using var test = new TestDatabase();
        var area = new PlaceService(test.Database, test.Audit, test.Log)
            .Ensure(TestData.Owner, PlaceKind.Customer, "Model Town").Value!;
        var imports = Imports(test);
        var preview = imports.PreviewCustomers(TestData.Owner,
            "Name,Phone,Phone 2,Address,Place External ID,Category,Opening udhaar,Credit limit\r\n" +
            "Stale Link Customer,0300-5550001,,House 1," + area.ExternalId + ",normal,0,0\r\n");
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(new PlaceService(test.Database, test.Audit, test.Log)
            .SetActive(TestData.Owner, area.Id, false).Ok);

        var applied = imports.ApplyCustomers(TestData.Owner, preview);
        Assert.False(applied.Ok);
        Assert.Contains("no longer resolves", applied.Error);
        Assert.Equal(0L, Count(test, "customers"));
    }

    [Fact]
    public void SupplierPhonePolicyIsCheckedBeforeAndAfterPreview()
    {
        using var test = new TestDatabase();
        var policy = new NativeFieldPolicyService(test.Database, test.Audit, test.Log);
        Assert.True(policy.EnsureDefaults().Ok);
        var field = policy.List(TestData.Owner).Value!.Single(row => row.FieldKey == "supplier.phone");
        var imports = Imports(test);
        const string csv = "Name,Phone,Opening payable\r\nNew Supplier,,500\r\n";
        var preview = imports.PreviewSuppliers(TestData.Owner, csv);
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(policy.SetRequired(TestData.Owner, field.Id, true, false).Ok);
        Assert.False(imports.ApplySuppliers(TestData.Owner, preview).Ok);
        Assert.Equal(0L, Count(test, "suppliers"));
        var again = imports.PreviewSuppliers(TestData.Owner, csv);
        Assert.False(again.CanApply);
        Assert.Contains(again.Rows, row => row.Message.Contains("phone"));
    }

    [Fact]
    public void SupplierAgencyPolicyIsCheckedBeforeAndAfterPreview()
    {
        using var test = new TestDatabase();
        var policy = new NativeFieldPolicyService(test.Database, test.Audit, test.Log);
        Assert.True(policy.EnsureDefaults().Ok);
        var field = policy.List(TestData.Owner).Value!.Single(row => row.FieldKey == "supplier.agency");
        var imports = Imports(test);
        const string csv = "Name,Agency,Opening payable\r\nNew Supplier,,500\r\n";
        var preview = imports.PreviewSuppliers(TestData.Owner, csv);
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(policy.SetRequired(TestData.Owner, field.Id, true, false).Ok);
        Assert.False(imports.ApplySuppliers(TestData.Owner, preview).Ok);
        Assert.Equal(0L, Count(test, "suppliers"));
        Assert.False(imports.PreviewSuppliers(TestData.Owner, csv).CanApply);
    }

    [Fact]
    public void ASupplier_KeepsHisOpeningPayable()
    {
        using var test = new TestDatabase();
        var existingSupplier = TestData.AddSupplier(test, name: "Existing limit stays");
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE suppliers SET credit_limit_paisa=765432 WHERE id=@id;", new { id = existingSupplier }));

        var imports = Imports(test);

        var preview = imports.PreviewSuppliers(TestData.Owner, "Name,Phone,Agency,Opening payable\r\nGSK,042-111,GSK Pakistan,25000\r\n");

        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.Contains("Rs 10,000", preview.Rows.Single(row => row.IsReady).Detail);

        var imported = imports.ApplySuppliers(TestData.Owner, preview);
        Assert.True(imported.Ok, imported.Error);

        Assert.Equal(2500000L, Convert.ToInt64(Scalar(test,
            "SELECT opening_balance_paisa FROM suppliers WHERE name = 'GSK';")));
        Assert.Equal(2500000L, Convert.ToInt64(Scalar(test,
            "SELECT balance_paisa FROM suppliers WHERE name = 'GSK';")));
        Assert.Equal(PartnerService.DefaultNewSupplierCreditLimitPaisa, Convert.ToInt64(Scalar(test,
            "SELECT credit_limit_paisa FROM suppliers WHERE name = 'GSK';")));
        Assert.Equal(765432L, Convert.ToInt64(Scalar(test,
            "SELECT credit_limit_paisa FROM suppliers WHERE id = " + existingSupplier + ";")));
    }

    // ============================== price change ==============================

    [Fact]
    public void APercentChange_IsRoundedToWholePaisaAndAudited()
    {
        using var test = new TestDatabase();

        var productId = TestData.AddProduct(test, costPaisa: 20000, retailPaisa: 30000);
        var imports = Imports(test);

        var preview = imports.PreviewPrices(TestData.Owner,
            new PriceChangeRequest { Kind = PriceChangeKind.Percent, Amount = 10m });

        Assert.Single(preview.Rows);
        Assert.Equal(33000L, preview.Rows[0].NewRetailPaisa);   // 300 × 1.10
        Assert.True(preview.CanApply, preview.SummaryText);

        var applied = imports.ApplyPrices(TestData.Owner, preview);
        Assert.True(applied.Ok, applied.Error);
        Assert.Equal(1, applied.Value!.Changed);

        Assert.Equal(33000L, Convert.ToInt64(Scalar(test,
            $"SELECT retail_paisa FROM products WHERE id = {productId};")));

        // Old value and new value both in the black box: a price is money.
        Assert.Equal(1L, Count(test, "audit_logs WHERE action = 'price_change'"));
    }

    [Fact]
    public void AChangeThatWouldSellBelowCost_IsRefusedAndNothingIsWritten()
    {
        using var test = new TestDatabase();

        var productId = TestData.AddProduct(test, costPaisa: 20000, retailPaisa: 21000);
        var imports = Imports(test);

        var preview = imports.PreviewPrices(TestData.Owner,
            new PriceChangeRequest { Kind = PriceChangeKind.Percent, Amount = -10m });

        // 210 - 10% = 189, which is below the cost of 200.
        Assert.Equal(1, preview.BelowCostCount);
        Assert.False(preview.CanApply);

        var applied = imports.ApplyPrices(TestData.Owner, preview);
        Assert.False(applied.Ok);

        Assert.Equal(21000L, Convert.ToInt64(Scalar(test,
            $"SELECT retail_paisa FROM products WHERE id = {productId};")));
    }

    [Fact]
    public void LoweringTheCostToo_MakesTheSamePercentSafe()
    {
        using var test = new TestDatabase();

        var productId = TestData.AddProduct(test, costPaisa: 20000, retailPaisa: 30000);
        var imports = Imports(test);

        var preview = imports.PreviewPrices(TestData.Owner,
            new PriceChangeRequest { Kind = PriceChangeKind.Percent, Amount = -10m, IncludeCost = true });

        Assert.Equal(0, preview.BelowCostCount);
        Assert.True(preview.CanApply, preview.SummaryText);

        Assert.True(imports.ApplyPrices(TestData.Owner, preview).Ok);

        Assert.Equal(27000L, Convert.ToInt64(Scalar(test,
            $"SELECT retail_paisa FROM products WHERE id = {productId};")));
        Assert.Equal(18000L, Convert.ToInt64(Scalar(test,
            $"SELECT cost_paisa FROM products WHERE id = {productId};")));
    }

    // ================================ export ================================

    [Fact]
    public void TheExport_IsAFileExcelCanOpen()
    {
        using var test = new TestDatabase();

        TestData.AddProduct(test, name: "Panadol 500mg", retailPaisa: 12000, costPaisa: 9000);

        var exported = Imports(test).ExportProducts(TestData.Owner);

        Assert.True(exported.Ok, exported.Error);

        var rows = CsvReader.Parse(exported.Value!);

        Assert.Equal(2, rows.Count);
        Assert.Equal("Id", rows[0][0]);
        Assert.Equal("Panadol 500mg", rows[1][1]);
        Assert.Contains("120", rows[1][11]);         // the retail rate in rupees, as typed in Excel
        Assert.Contains("100", rows[1][14]);         // the stock on the shelf
    }

    [Fact]
    public void ACashierCannotExportTheShopBooks()
    {
        using var test = new TestDatabase();

        var exported = Imports(test).ExportCustomers(TestData.Cashier(test));

        Assert.False(exported.Ok);
        Assert.NotNull(exported.Error);
    }

    // ================================ helpers ================================

    private static ImportService Imports(TestDatabase test) =>
        new(test.Database, test.Audit,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log, test.Settings);

    private static long Count(TestDatabase test, string fromWhere) =>
        test.Database.Tx(connection => Convert.ToInt64(
            test.Database.Scalar(connection, "SELECT COUNT(1) FROM " + fromWhere + ";") ?? 0L));

    private static int CustomerId(TestDatabase test, string name) =>
        test.Database.Tx(connection => Convert.ToInt32(
            test.Database.Scalar(connection, "SELECT id FROM customers WHERE name = @name;", new { name }) ?? 0));

    /// <summary>One value from one query - the smallest possible way to inspect what was written.</summary>
    private static object? Scalar(TestDatabase test, string sql) =>
        test.Database.Tx(connection => test.Database.Scalar(connection, sql));
}
