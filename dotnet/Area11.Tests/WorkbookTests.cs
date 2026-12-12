using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>T-10: real Open XML files and the safe all-data/bulk-update workflow (Spec 24).</summary>
public sealed class WorkbookTests
{
    [Fact]
    public void XlsxRoundTrip_KeepsUnicodeLeadingZerosAndFormulaText()
    {
        var workbook = new XlsxWorkbook();
        var sheet = new XlsxSheet { Name = "Products" };
        sheet.Rows.Add(new List<string> { "Name", "Barcode", "Notes" });
        sheet.Rows.Add(new List<string> { "=1+1", "0012300", "علی\ntwo lines" });
        workbook.Sheets.Add(sheet);

        var bytes = XlsxFile.Write(workbook);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        var read = XlsxFile.Read(bytes);
        Assert.Equal("=1+1", read.Sheet("Products")!.Rows[1][0]);
        Assert.Equal("0012300", read.Sheet("Products")!.Rows[1][1]);
        Assert.Equal("علی\ntwo lines", read.Sheet("Products")!.Rows[1][2]);

        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        Assert.DoesNotContain("<f", reader.ReadToEnd()); // text that starts '=' never becomes a formula
    }

    [Fact]
    public void Reader_UnderstandsSharedStringsAndRealExcelDateCells()
    {
        var workbook = new XlsxWorkbook();
        workbook.Sheets.Add(new XlsxSheet
        {
            Name = "Products",
            Rows =
            {
                new List<string> { "Name", "Expiry" },
                new List<string> { "Panadol", "2027-06-30" },
                new List<string> { "ISO date", "2028-01-15" }
            }
        });
        var bytes = XlsxFile.Write(workbook);
        var main = (XNamespace)"http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        // MemoryStream(byte[]) is fixed-size. Update needs room to add sharedStrings.xml below.
        using var output = new MemoryStream(bytes.Length + 4096);
        output.Write(bytes, 0, bytes.Length);
        output.Position = 0;
        using (var zip = new ZipArchive(output, ZipArchiveMode.Update, leaveOpen: true))
        {
            var sheetDocument = Load(zip.GetEntry("xl/worksheets/sheet1.xml")!);
            var dataCells = sheetDocument.Descendants(main + "c").ToList();
            dataCells[2].ReplaceWith(new XElement(main + "c",
                new XAttribute("r", "A2"), new XAttribute("t", "s"),
                new XElement(main + "v", "0")));
            dataCells[3].ReplaceWith(new XElement(main + "c",
                new XAttribute("r", "B2"), new XAttribute("t", "n"), new XAttribute("s", "1"),
                new XElement(main + "v", new DateTime(2027, 6, 30).ToOADate().ToString(CultureInfo.InvariantCulture))));
            dataCells[5].ReplaceWith(new XElement(main + "c",
                new XAttribute("r", "B3"), new XAttribute("t", "d"),
                new XElement(main + "v", "2028-01-15")));
            Replace(zip, "xl/worksheets/sheet1.xml", sheetDocument);

            var shared = XDocument.Parse("<sst xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" count=\"1\" uniqueCount=\"1\"><si><t>Panadol</t></si></sst>");
            Replace(zip, "xl/sharedStrings.xml", shared);

            var stylesDocument = Load(zip.GetEntry("xl/styles.xml")!);
            var formats = stylesDocument.Descendants(main + "cellXfs").Single().Elements(main + "xf").ToList();
            formats[1].SetAttributeValue("numFmtId", "14");
            Replace(zip, "xl/styles.xml", stylesDocument);
        }

        var read = XlsxFile.Read(output.ToArray());
        Assert.Equal("Panadol", read.Sheet("Products")!.Rows[1][0]);
        Assert.Equal("2027-06-30", read.Sheet("Products")!.Rows[1][1]);
        Assert.Equal("2028-01-15", read.Sheet("Products")!.Rows[2][1]);
    }

    [Fact]
    public void Template_HasFiveSheetsAndPortableContactColumns_AndWorkbookImportUsesTheMatchingOne()
    {
        using var test = new TestDatabase();
        var workbook = XlsxFile.Read(WorkbookService.Template());
        Assert.Equal(new[] { "Products", "Customers", "Suppliers", "Places", "Instructions" },
            workbook.Sheets.Select(sheet => sheet.Name));
        Assert.Equal(ImportService.CustomerColumns, workbook.Sheet("Customers")!.Rows[0].ToArray());
        Assert.Equal(ImportService.SupplierColumns, workbook.Sheet("Suppliers")!.Rows[0].ToArray());
        Assert.Equal(ImportService.PlaceColumns, workbook.Sheet("Places")!.Rows[0].ToArray());
        var instructions = string.Join("\n", workbook.Sheet("Instructions")!.Rows.SelectMany(row => row));
        Assert.Contains("Place External ID", instructions);

        var products = workbook.Sheet("Products")!;
        products.Rows.Add(new List<string>());
        Set(products, 1, "Name", "Imported XLSX medicine");
        Set(products, 1, "Retail", "120");
        Set(products, 1, "Cost", "90");
        Set(products, 1, "Opening qty", "0");

        var preview = Imports(test).PreviewWorkbook(TestData.Owner, "Products", XlsxFile.Write(workbook));
        Assert.Equal(1, preview.ReadyCount);
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.Equal(0L, Count(test, "products")); // preview still writes nothing
    }

    [Fact]
    public void NativeTemplate_ImportsPlacesAndPartnerContactsByExternalId()
    {
        using var test = new TestDatabase();
        var imports = Imports(test);
        var workbook = XlsxFile.Read(WorkbookService.Template());

        var places = workbook.Sheet("Places")!;
        places.Rows.Add(new List<string>());
        Set(places, 1, "External ID", "area-001");
        Set(places, 1, "Name", "Satellite Town");
        Set(places, 1, "Type", PlaceKind.Customer);
        places.Rows.Add(new List<string>());
        Set(places, 2, "External ID", "city-001");
        Set(places, 2, "Name", "Multan");
        Set(places, 2, "Type", PlaceKind.Supplier);

        var placesPreview = imports.PreviewWorkbook(TestData.Owner, "Places", XlsxFile.Write(workbook));
        Assert.True(placesPreview.CanApply, placesPreview.SummaryText);
        Assert.Equal(2, placesPreview.ReadyCount);
        Assert.True(imports.ApplyPlaces(TestData.Owner, placesPreview).Ok);

        var customers = workbook.Sheet("Customers")!;
        customers.Rows.Add(new List<string>());
        Set(customers, 1, "Name", "XLSX Customer");
        Set(customers, 1, "Phone", "0300-1112233");
        Set(customers, 1, "Phone 2", "0321-4445566");
        Set(customers, 1, "Address", "House 3, Street 8\nGujranwala");
        Set(customers, 1, "Place External ID", "Satellite Town");
        Set(customers, 1, "Category", "normal");
        Set(customers, 1, "Opening udhaar", "0");
        Set(customers, 1, "Credit limit", "0");
        var nameInsteadOfId = imports.PreviewWorkbook(TestData.Owner, "Customers", XlsxFile.Write(workbook));
        Assert.False(nameInsteadOfId.CanApply);
        Assert.Contains(nameInsteadOfId.Rows, row => row.IsError && row.Message.Contains("External ID"));

        Set(customers, 1, "Place External ID", "area-001");
        var customerPreview = imports.PreviewWorkbook(TestData.Owner, "Customers", XlsxFile.Write(workbook));
        Assert.True(customerPreview.CanApply, customerPreview.SummaryText);
        Assert.True(imports.ApplyCustomers(TestData.Owner, customerPreview).Ok);

        var suppliers = workbook.Sheet("Suppliers")!;
        suppliers.Rows.Add(new List<string>());
        Set(suppliers, 1, "Name", "XLSX Supplier");
        Set(suppliers, 1, "Phone", "042-1112233");
        Set(suppliers, 1, "Agency", "GSK Pakistan");
        Set(suppliers, 1, "Address", "Warehouse 4, Lahore");
        Set(suppliers, 1, "Place External ID", "city-001");
        Set(suppliers, 1, "Opening payable", "0");
        var supplierPreview = imports.PreviewWorkbook(TestData.Owner, "Suppliers", XlsxFile.Write(workbook));
        Assert.True(supplierPreview.CanApply, supplierPreview.SummaryText);
        Assert.True(imports.ApplySuppliers(TestData.Owner, supplierPreview).Ok);

        Assert.Equal("0321-4445566", Scalar(test, "SELECT phone2 FROM customers WHERE name = 'XLSX Customer';")?.ToString());
        Assert.Equal("House 3, Street 8\nGujranwala", Scalar(test,
            "SELECT address FROM customers WHERE name = 'XLSX Customer';")?.ToString());
        Assert.Equal("Satellite Town", Scalar(test, @"
SELECT p.name FROM places p JOIN customers c ON c.place_id = p.id WHERE c.name = 'XLSX Customer';")?.ToString());
        Assert.Equal("Warehouse 4, Lahore", Scalar(test, "SELECT address FROM suppliers WHERE name = 'XLSX Supplier';")?.ToString());
        Assert.Equal("Multan", Scalar(test, @"
SELECT p.name FROM places p JOIN suppliers s ON s.place_id = p.id WHERE s.name = 'XLSX Supplier';")?.ToString());
    }

    [Fact]
    public void NativeExports_IncludePartnerContactsAndPortablePlaces()
    {
        using var test = new TestDatabase();
        var area = new PlaceService(test.Database, test.Audit, test.Log)
            .Ensure(TestData.Owner, PlaceKind.Customer, "Model Town").Value!;
        var city = new PlaceService(test.Database, test.Audit, test.Log)
            .Ensure(TestData.Owner, PlaceKind.Supplier, "Faisalabad").Value!;
        var customerId = TestData.AddCustomer(test, name: "Native Customer");
        var supplierId = TestData.AddSupplier(test, name: "Native Supplier");
        test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
UPDATE customers SET phone2 = '0321-1234567', address = 'Street 2, Block C', place_id = @placeId WHERE id = @id;",
                new { id = customerId, placeId = area.Id });
            test.Database.Execute(connection, @"
UPDATE suppliers SET address = 'Warehouse 9, City Centre', place_id = @placeId WHERE id = @id;",
                new { id = supplierId, placeId = city.Id });
        });

        var customersResult = Workbooks(test).ExportList(TestData.Owner, "Customers");
        Assert.True(customersResult.Ok, customersResult.Error);
        var customerSheet = XlsxFile.Read(customersResult.Value!).Sheet("Customers")!;
        Assert.Equal("0321-1234567", Cell(customerSheet, 1, "Phone 2"));
        Assert.Equal("Street 2, Block C", Cell(customerSheet, 1, "Address"));
        Assert.Equal(area.ExternalId, Cell(customerSheet, 1, "Place External ID"));

        var suppliersResult = Workbooks(test).ExportList(TestData.Owner, "Suppliers");
        Assert.True(suppliersResult.Ok, suppliersResult.Error);
        var supplierSheet = XlsxFile.Read(suppliersResult.Value!).Sheet("Suppliers")!;
        Assert.Equal("Warehouse 9, City Centre", Cell(supplierSheet, 1, "Address"));
        Assert.Equal(city.ExternalId, Cell(supplierSheet, 1, "Place External ID"));

        var placesResult = Workbooks(test).ExportList(TestData.Owner, "Places");
        Assert.True(placesResult.Ok, placesResult.Error);
        var placeSheet = XlsxFile.Read(placesResult.Value!).Sheet("Places")!;
        Assert.Contains(placeSheet.Rows.Skip(1), row => row[0] == area.ExternalId && row[1] == "Model Town" && row[2] == PlaceKind.Customer);
        Assert.Contains(placeSheet.Rows.Skip(1), row => row[0] == city.ExternalId && row[1] == "Faisalabad" && row[2] == PlaceKind.Supplier);
    }

    [Fact]
    public void NativeListExport_IsRealXlsxWithTheSameRupeeValues()
    {
        using var test = new TestDatabase();
        TestData.AddProduct(test, name: "Panadol 500mg", retailPaisa: 12000, costPaisa: 9000);

        var exported = Workbooks(test).ExportList(TestData.Owner, "Products");
        Assert.True(exported.Ok, exported.Error);
        var workbook = XlsxFile.Read(exported.Value!);
        var products = workbook.Sheet("Products")!;

        Assert.Equal("Panadol 500mg", Cell(products, 1, "Name"));
        Assert.Equal("120", Cell(products, 1, "Retail"));
        Assert.Equal("100", Cell(products, 1, "Stock on shelf"));
        Assert.NotNull(workbook.Sheet("Instructions"));
    }

    [Fact]
    public void AllDataDownload_HasEightSheetsWithoutPhotosSecretsOrCounters()
    {
        using var test = new TestDatabase();
        TestData.AddProduct(test);
        var customerId = TestData.AddCustomer(test);
        var supplierId = TestData.AddSupplier(test);
        var area = new PlaceService(test.Database, test.Audit, test.Log)
            .Ensure(TestData.Owner, PlaceKind.Customer, "Satellite Town").Value!;
        var city = new PlaceService(test.Database, test.Audit, test.Log)
            .Ensure(TestData.Owner, PlaceKind.Supplier, "Lahore").Value!;
        test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
UPDATE customers SET phone2 = '0321-7654321', address = 'House 4, Street 5', place_id = @placeId WHERE id = @id;",
                new { id = customerId, placeId = area.Id });
            test.Database.Execute(connection, @"
UPDATE suppliers SET address = 'Warehouse 3, Lahore', place_id = @placeId WHERE id = @id;",
                new { id = supplierId, placeId = city.Id });
        });

        var exported = Workbooks(test).ExportAll(TestData.Owner);
        Assert.True(exported.Ok, exported.Error);
        var workbook = XlsxFile.Read(exported.Value!);
        Assert.Equal(new[]
        {
            "Products", "Customers", "Suppliers", "Categories", "Companies", "Batches", "Settings", "Instructions"
        }, workbook.Sheets.Select(sheet => sheet.Name));
        var customers = workbook.Sheet("Customers")!;
        Assert.Equal("0321-7654321", Cell(customers, 1, "Phone 2"));
        Assert.Equal("House 4, Street 5", Cell(customers, 1, "Address"));
        Assert.Equal(area.ExternalId, Cell(customers, 1, "Place External ID"));
        var suppliers = workbook.Sheet("Suppliers")!;
        Assert.Equal("Warehouse 3, Lahore", Cell(suppliers, 1, "Address"));
        Assert.Equal(city.ExternalId, Cell(suppliers, 1, "Place External ID"));
        Assert.Contains("**CLEAR**", string.Join("\n",
            workbook.Sheet("Instructions")!.Rows.SelectMany(row => row)));

        foreach (var sheet in workbook.Sheets.Where(sheet => sheet.Rows.Count > 0))
        {
            Assert.DoesNotContain(sheet.Rows[0], heading => heading.Contains("photo", StringComparison.OrdinalIgnoreCase));
        }

        var settings = workbook.Sheet("Settings")!;
        var keys = settings.Rows.Skip(1).Select(row => row[0]).ToList();
        Assert.Contains("store.name", keys);
        Assert.DoesNotContain("sync.key", keys);
        Assert.DoesNotContain("security.pinLength", keys);
        Assert.DoesNotContain("bill.nextSaleNo", keys);
        Assert.DoesNotContain("security.recoveryWordHash", keys);
    }

    [Fact]
    public void BulkApply_ShowsBeforeAfter_ClearsAndAuditsWithoutTouchingStock()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test, retailPaisa: 30000);
        Execute(test, "UPDATE products SET generic = 'Paracetamol' WHERE id = " + productId + ";");
        var workbook = Download(test);
        var products = workbook.Sheet("Products")!;
        var row = RowWithId(products, productId);
        Set(products, row, "Name", "Panadol Extra");
        Set(products, row, "Retail", "350");
        Set(products, row, "Generic", "**CLEAR**");
        var bytes = XlsxFile.Write(workbook);

        var previewResult = Workbooks(test).PreviewBulk(TestData.Owner, bytes, includeSettings: false);
        Assert.True(previewResult.Ok, previewResult.Error);
        var preview = previewResult.Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        var changed = preview.Rows.Single(entry => entry.IsReady);
        Assert.Contains(changed.Changes, change => change.Field == "Name" && change.Before == "Panadol 500mg" && change.After == "Panadol Extra");
        Assert.Contains(changed.Changes, change => change.Field == "Generic" && change.Before == "Paracetamol" && change.After == "");
        Assert.Equal(30000L, Convert.ToInt64(Scalar(test, "SELECT retail_paisa FROM products WHERE id = " + productId + ";")));

        var applied = Workbooks(test).ApplyBulk(TestData.Owner, preview);
        Assert.True(applied.Ok, applied.Error);
        Assert.Equal(35000L, Convert.ToInt64(Scalar(test, "SELECT retail_paisa FROM products WHERE id = " + productId + ";")));
        Assert.Equal("Panadol Extra", Scalar(test, "SELECT name FROM products WHERE id = " + productId + ";"));
        Assert.Null(Scalar(test, "SELECT generic FROM products WHERE id = " + productId + ";"));
        Assert.Equal(100d, Convert.ToDouble(Scalar(test, "SELECT qty_base FROM batches WHERE product_id = " + productId + ";")));
        Assert.Equal(1L, Count(test, "audit_logs WHERE action = 'workbook_update'"));
    }

    [Fact]
    public void WorkbookClearToken_IsExactlyDoubleStarClearForTextAndPlaceLinks()
    {
        using var test = new TestDatabase();
        var customerId = TestData.AddCustomer(test, name: "Clear Token Customer");
        var area = new PlaceService(test.Database, test.Audit, test.Log)
            .Ensure(TestData.Owner, PlaceKind.Customer, "Satellite Town").Value!;
        Execute(test, "UPDATE customers SET phone2 = '0321-5550000', place_id = " + area.Id + " WHERE id = " + customerId + ";");
        var workbook = Download(test);
        var customers = workbook.Sheet("Customers")!;
        var row = RowWithId(customers, customerId);
        var service = Workbooks(test);

        Set(customers, row, "Phone 2", "__CLEAR__");
        Set(customers, row, "Place External ID", "__CLEAR__");
        var oldToken = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.False(oldToken.CanApply);
        Assert.Contains(oldToken.Rows, entry => entry.IsError && entry.Message.Contains("exactly **CLEAR**"));

        Set(customers, row, "Phone 2", "**CLEAR**");
        Set(customers, row, "Place External ID", "**CLEAR**");
        var clear = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.True(clear.CanApply, clear.SummaryText);
        var applied = service.ApplyBulk(TestData.Owner, clear);
        Assert.True(applied.Ok, applied.Error);
        Assert.Null(Scalar(test, "SELECT phone2 FROM customers WHERE id = " + customerId + ";"));
        Assert.Null(Scalar(test, "SELECT place_id FROM customers WHERE id = " + customerId + ";"));
    }

    [Fact]
    public void BulkUpdate_RequiresAnActiveManagedUnit_AndRechecksAtApply()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test);
        var service = Workbooks(test);
        var workbook = Download(test);
        var products = workbook.Sheet("Products")!;
        Set(products, RowWithId(products, productId), "Base unit", "not-a-unit");
        var unknown = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.False(unknown.CanApply);
        Assert.Contains(unknown.Rows, row => row.IsError && row.Message.Contains("active managed list"));
        Assert.Equal("tablet", Scalar(test, "SELECT base_unit FROM products WHERE id = " + productId + ";"));

        var catalog = new ProductService(test.Database, test.Audit, test.Log);
        var unit = catalog.AddUnit(TestData.Owner, "vial").Value;
        workbook = Download(test);
        products = workbook.Sheet("Products")!;
        Set(products, RowWithId(products, productId), "Base unit", "  VIAL  ");
        var preview = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(catalog.SetUnitActive(TestData.Owner, unit, false).Ok);
        var stale = service.ApplyBulk(TestData.Owner, preview);
        Assert.False(stale.Ok);
        Assert.Equal("tablet", Scalar(test, "SELECT base_unit FROM products WHERE id = " + productId + ";"));

        Assert.True(catalog.SetUnitActive(TestData.Owner, unit, true).Ok);
        var applied = service.ApplyBulk(TestData.Owner, preview);
        Assert.True(applied.Ok, applied.Error);
        Assert.Equal("vial", Scalar(test, "SELECT base_unit FROM products WHERE id = " + productId + ";"));
    }

    [Fact]
    public void BulkUpdate_UploadingTheAppliedFileAgainMeansZeroChanges()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test);
        var workbook = Download(test);
        var products = workbook.Sheet("Products")!;
        Set(products, RowWithId(products, productId), "Name", "Only changed once");
        var bytes = XlsxFile.Write(workbook);
        var service = Workbooks(test);

        var first = service.PreviewBulk(TestData.Owner, bytes, false).Value!;
        Assert.True(service.ApplyBulk(TestData.Owner, first).Ok);
        var second = service.PreviewBulk(TestData.Owner, bytes, false).Value!;

        Assert.Equal(0, second.ChangeCount);
        Assert.Equal(0, second.ErrorCount);
        Assert.False(second.CanApply);
        Assert.Contains(second.Rows, row => row.Sheet == "Products" && row.IsSame);
        Assert.Equal(1L, Count(test, "audit_logs WHERE action = 'workbook_update'"));
    }

    [Fact]
    public void BulkUpdate_RefusesStockAndAccountBalanceChanges()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test);
        var otherId = TestData.AddProduct(test, name: "Pack barcode owner");
        var customerId = TestData.AddCustomer(test);
        // The pack belongs to the FIRST product; the second product's edit must collide with
        // another medicine's active pack. Assigning both to otherId tests a valid same-product edit.
        Execute(test, "INSERT INTO product_barcodes(product_id, barcode, pack, active) VALUES("
            + productId + ", 'PACK-999', 'box', 1);");
        var workbook = Download(test);
        var products = workbook.Sheet("Products")!;
        var customers = workbook.Sheet("Customers")!;
        Set(products, RowWithId(products, productId), "Stock on shelf", "999");
        Set(products, RowWithId(products, otherId), "Barcode", "PACK-999");
        Set(customers, RowWithId(customers, customerId), "Udhaar now", "999");

        var preview = Workbooks(test).PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.True(preview.ErrorCount >= 3, preview.SummaryText);
        Assert.Equal(0, preview.ChangeCount); // no protected edit may slip through as a valid change
        Assert.False(preview.CanApply);
        var messages = string.Join(" ", preview.Rows.Where(row => row.IsError).Select(row => row.Message));
        Assert.Contains("read-only", messages);
        Assert.Contains("active pack barcodes", messages);
        Assert.False(Workbooks(test).ApplyBulk(TestData.Owner, preview).Ok);
        Assert.Equal(100d, Convert.ToDouble(Scalar(test, "SELECT qty_base FROM batches WHERE product_id = " + productId + ";")));
        Assert.Equal(0L, Convert.ToInt64(Scalar(test, "SELECT balance_paisa FROM customers WHERE id = " + customerId + ";")));
    }

    [Fact]
    public void BulkUpdate_SettingsNeedTheTick_AndKeepStringNumberAndArrayTypes()
    {
        using var test = new TestDatabase();
        var workbook = Download(test);
        var settings = workbook.Sheet("Settings")!;
        Set(settings, RowWithKey(settings, "store.name"), "Value", "Workbook Pharmacy");
        Set(settings, RowWithKey(settings, "tax.percent"), "Value", "12.5");
        Set(settings, RowWithKey(settings, "expiry.levels"), "Value", "[{\"level\":1,\"days\":300},{\"level\":2,\"days\":180},{\"level\":3,\"days\":90}]");
        var bytes = XlsxFile.Write(workbook);
        var service = Workbooks(test);

        var withoutTick = service.PreviewBulk(TestData.Owner, bytes, includeSettings: false).Value!;
        Assert.Equal(0, withoutTick.ChangeCount);
        Assert.True(withoutTick.SkippedCount > 0);
        Assert.Equal("Area11 Pharmacy", test.Settings.GetString("store.name"));

        var preview = service.PreviewBulk(TestData.Owner, bytes, includeSettings: true).Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.Equal(3, preview.ChangeCount);
        var applied = service.ApplyBulk(TestData.Owner, preview);
        Assert.True(applied.Ok, applied.Error);

        Assert.Equal("Workbook Pharmacy", test.Settings.GetString("store.name"));
        using (var tax = JsonDocument.Parse(test.Settings.GetRaw("tax.percent")))
        {
            Assert.Equal(JsonValueKind.Number, tax.RootElement.ValueKind);
            Assert.Equal(12.5m, tax.RootElement.GetDecimal());
        }

        using var levels = JsonDocument.Parse(test.Settings.GetRaw("expiry.levels"));
        Assert.Equal(JsonValueKind.Array, levels.RootElement.ValueKind);
        Assert.Equal(300, levels.RootElement[0].GetProperty("days").GetInt32());
    }

    [Fact]
    public void BulkUpdate_LockedSettingsCannotBeAddedByHand()
    {
        using var test = new TestDatabase();
        var workbook = Download(test);
        var settings = workbook.Sheet("Settings")!;
        settings.Rows.Add(new List<string> { "security.pinLength", "8", "number", "not-a-snapshot" });

        var preview = Workbooks(test).PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), true).Value!;
        Assert.Contains(preview.Rows, row => row.IsError && row.Key == "security.pinLength" && row.Message.Contains("locked"));
        Assert.False(preview.CanApply);
        Assert.Equal(4, test.Settings.GetInt("security.pinLength"));
    }

    [Fact]
    public void BulkUpdate_ImportAndSettingsAloneCannotExposeMixedFinancialWorkbook()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test);
        var cashier = TestData.Cashier(test);
        // D-113: delegated bulk access does not replace independent financial grants/main.
        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT INTO user_permissions(user_id, module_key, allowed)
VALUES(@id, 'import', 1), (@id, 'settings', 1);", new { id = cashier.Id }));
        var workbook = Download(test);
        var products = workbook.Sheet("Products")!;
        Set(products, RowWithId(products, productId), "Name", "Not for a cashier");
        var bytes = XlsxFile.Write(workbook);
        var service = Workbooks(test);

        Assert.False(service.ExportAll(cashier).Ok);
        Assert.False(service.PreviewBulk(cashier, bytes, false).Ok);
        var ownerPreview = service.PreviewBulk(TestData.Owner, bytes, false).Value!;
        Assert.False(service.ApplyBulk(cashier, ownerPreview).Ok);
        Assert.Equal("Panadol 500mg", Scalar(test, "SELECT name FROM products WHERE id = " + productId + ";"));
    }

    [Fact]
    public void BulkApply_StaleLaterRowRollsBackTheEarlierValidRow()
    {
        using var test = new TestDatabase();
        var firstId = TestData.AddProduct(test, name: "First medicine");
        var secondId = TestData.AddProduct(test, name: "Second medicine");
        var workbook = Download(test);
        var products = workbook.Sheet("Products")!;
        Set(products, RowWithId(products, firstId), "Name", "First from workbook");
        Set(products, RowWithId(products, secondId), "Name", "Second from workbook");
        var preview = Workbooks(test).PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.Equal(2, preview.ChangeCount);

        Execute(test, "UPDATE products SET name = 'Second changed elsewhere' WHERE id = " + secondId + ";");
        var applied = Workbooks(test).ApplyBulk(TestData.Owner, preview);

        Assert.False(applied.Ok);
        Assert.Contains("rolled back", applied.Error);
        Assert.Equal("First medicine", Scalar(test, "SELECT name FROM products WHERE id = " + firstId + ";"));
        Assert.Equal("Second changed elsewhere", Scalar(test, "SELECT name FROM products WHERE id = " + secondId + ";"));
        Assert.Equal(0L, Count(test, "audit_logs WHERE action = 'workbook_update'"));

        // A field outside the plan can stale it too: proposed Retail 350 must not survive a
        // concurrent Cost increase to 400. The whole original row is rechecked before writing.
        var fresh = Download(test);
        var freshProducts = fresh.Sheet("Products")!;
        Set(freshProducts, RowWithId(freshProducts, firstId), "Retail", "350");
        var pricePreview = Workbooks(test).PreviewBulk(TestData.Owner, XlsxFile.Write(fresh), false).Value!;
        Assert.True(pricePreview.CanApply, pricePreview.SummaryText);
        var oldRetail = Convert.ToInt64(Scalar(test, "SELECT retail_paisa FROM products WHERE id = " + firstId + ";"));
        Execute(test, "UPDATE products SET cost_paisa = 40000 WHERE id = " + firstId + ";");

        var stalePrice = Workbooks(test).ApplyBulk(TestData.Owner, pricePreview);
        Assert.False(stalePrice.Ok);
        Assert.Equal(oldRetail, Convert.ToInt64(Scalar(test, "SELECT retail_paisa FROM products WHERE id = " + firstId + ";")));
        Assert.Equal(40000L, Convert.ToInt64(Scalar(test, "SELECT cost_paisa FROM products WHERE id = " + firstId + ";")));
        Assert.Equal(0L, Count(test, "audit_logs WHERE action = 'workbook_update'"));
    }

    [Fact]
    public void BulkUpdate_BatchExpiryAlsoUpdatesItsMonth_NotItsQuantity()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test);
        var workbook = Download(test);
        var batches = workbook.Sheet("Batches")!;
        var batchId = Convert.ToInt32(Scalar(test, "SELECT id FROM batches WHERE product_id = " + productId + ";"));
        Set(batches, RowWithId(batches, batchId), "Expiry", "2028-01-15");

        var preview = Workbooks(test).PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        var applied = Workbooks(test).ApplyBulk(TestData.Owner, preview);
        Assert.True(applied.Ok, applied.Error);
        Assert.Equal("2028-01-15", Scalar(test, "SELECT expiry_date FROM batches WHERE id = " + batchId + ";"));
        Assert.Equal("2028-01", Scalar(test, "SELECT expiry_ym FROM batches WHERE id = " + batchId + ";"));
        Assert.Equal(100d, Convert.ToDouble(Scalar(test, "SELECT qty_base FROM batches WHERE id = " + batchId + ";")));
    }

    [Theory]
    [InlineData("product.generic", "Generic")]
    [InlineData("product.brand", "Brand")]
    [InlineData("product.rack", "Rack")]
    [InlineData("product.pack", "Pack")]
    public void ProductTextPolicyIsRecheckedAtWorkbookApply(string key, string heading)
    {
        using var test = new TestDatabase();
        var id = TestData.AddProduct(test);
        Execute(test, $"UPDATE products SET generic = 'salt', brand = 'brand', rack_no = 'rack', pack_size_label = 'pack' WHERE id = {id};");
        var policy = new NativeFieldPolicyService(test.Database, test.Audit, test.Log);
        Assert.True(policy.EnsureDefaults().Ok);
        var field = policy.List(TestData.Owner).Value!.Single(item => item.FieldKey == key);
        var workbook = Download(test);
        var sheet = workbook.Sheet("Products")!;
        Set(sheet, RowWithId(sheet, id), heading, "**CLEAR**");
        var service = Workbooks(test);
        var preview = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(policy.SetRequired(TestData.Owner, field.Id, true, false).Ok);
        var result = service.ApplyBulk(TestData.Owner, preview);
        Assert.False(result.Ok);
        Assert.Contains("required", result.Error ?? string.Empty);
        Assert.Equal(0L, Count(test, "audit_logs WHERE action = 'workbook_update'"));
        Assert.False(service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!.CanApply);
    }

    [Fact]
    public void SupplierAgencyPolicyIsRecheckedAtWorkbookApply()
    {
        using var test = new TestDatabase();
        var id = TestData.AddSupplier(test);
        var policy = new NativeFieldPolicyService(test.Database, test.Audit, test.Log);
        Assert.True(policy.EnsureDefaults().Ok);
        var field = policy.List(TestData.Owner).Value!.Single(row => row.FieldKey == "supplier.agency");
        var workbook = Download(test);
        var sheet = workbook.Sheet("Suppliers")!;
        Set(sheet, RowWithId(sheet, id), "Agency", "**CLEAR**");
        var service = Workbooks(test);
        var preview = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(policy.SetRequired(TestData.Owner, field.Id, true, false).Ok);
        var result = service.ApplyBulk(TestData.Owner, preview);
        Assert.False(result.Ok);
        Assert.Contains("agency", result.Error ?? string.Empty);
        Assert.Equal("GSK", Convert.ToString(Scalar(test, "SELECT agency FROM suppliers WHERE id = " + id + ";")));
        Assert.False(service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!.CanApply);
    }

    [Fact]
    public void SupplierPhonePolicyIsRecheckedAtWorkbookPreviewAndApply()
    {
        using var test = new TestDatabase();
        var id = TestData.AddSupplier(test);
        var policy = new NativeFieldPolicyService(test.Database, test.Audit, test.Log);
        Assert.True(policy.EnsureDefaults().Ok);
        var field = policy.List(TestData.Owner).Value!.Single(row => row.FieldKey == "supplier.phone");
        var workbook = Download(test);
        var sheet = workbook.Sheet("Suppliers")!;
        Set(sheet, RowWithId(sheet, id), "Phone", "**CLEAR**");
        var service = Workbooks(test);
        var preview = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(policy.SetRequired(TestData.Owner, field.Id, true, false).Ok);
        var applied = service.ApplyBulk(TestData.Owner, preview);
        Assert.False(applied.Ok);
        Assert.Contains("phone", applied.Error ?? string.Empty);
        Assert.Equal("042-1112233", Convert.ToString(Scalar(test, "SELECT phone FROM suppliers WHERE id = " + id + ";")));
        var again = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.False(again.CanApply);
        Assert.Contains(again.Rows, row => row.IsError && row.Message.Contains("phone"));
    }

    [Fact]
    public void BulkWorkbookCannotChangeCustomerLimitWithOnlyTheFileGrants()
    {
        using var test = new TestDatabase(); var id = TestData.AddCustomer(test);
        var user = TestData.Cashier(test); var permissions = TestData.Permissions(test);
        foreach (var module in new[] { Modules.Import, Modules.PurchaseCost, Modules.Profit })
            Assert.True(permissions.Set(TestData.Owner, user.Id, module, true).Ok);
        var workbook = Download(test); var sheet = workbook.Sheet("Customers")!;
        Set(sheet, RowWithId(sheet, id), "Credit limit", "900");
        var service = Workbooks(test);
        var preview = service.PreviewBulk(user, XlsxFile.Write(workbook), false).Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.False(service.ApplyBulk(user, preview).Ok);
        Assert.True(permissions.Set(TestData.Owner, user.Id, Modules.CustomersCreditLimit, true).Ok);
        Assert.True(service.ApplyBulk(user, preview).Ok);
    }

    [Fact]
    public void CustomerPhonePolicyIsRecheckedAtWorkbookPreviewAndApply()
    {
        using var test = new TestDatabase();
        var id = TestData.AddCustomer(test, phone: "03001234567");
        var policy = new NativeFieldPolicyService(test.Database, test.Audit, test.Log);
        Assert.True(policy.EnsureDefaults().Ok);
        var field = policy.List(TestData.Owner).Value!.Single(item => item.FieldKey == "customer.phone");
        var workbook = Download(test);
        var sheet = workbook.Sheet("Customers")!;
        Set(sheet, RowWithId(sheet, id), "Phone", "**CLEAR**");
        var service = Workbooks(test);
        var preview = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.True(policy.SetRequired(TestData.Owner, field.Id, true, false).Ok);
        var applied = service.ApplyBulk(TestData.Owner, preview);
        Assert.False(applied.Ok);
        Assert.Contains("phone", applied.Error ?? string.Empty);
        Assert.Equal("03001234567", Convert.ToString(Scalar(test, "SELECT phone FROM customers WHERE id = " + id + ";")));
        var again = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.False(again.CanApply);
        Assert.Contains(again.Rows, row => row.IsError && row.Message.Contains("phone"));
    }

    [Fact]
    public void BulkCategoryChangeRefusesClearingOrPromotingAnExistingTag()
    {
        using var test = new TestDatabase();
        var id = TestData.AddProduct(test);
        var primary = Convert.ToInt32(Scalar(test, "SELECT id FROM categories WHERE active = 1 ORDER BY id LIMIT 1;"));
        var tag = Convert.ToInt32(Scalar(test, "SELECT id FROM categories WHERE active = 1 ORDER BY id LIMIT 1 OFFSET 1;"));
        Execute(test, $"UPDATE products SET category_id = {primary} WHERE id = {id};");
        Execute(test, $"INSERT INTO product_category_tags(product_id, category_id) VALUES({id}, {tag});");
        var workbook = Download(test);
        var sheet = workbook.Sheet("Products")!;
        var row = RowWithId(sheet, id);
        var service = Workbooks(test);

        Set(sheet, row, "Category Id", "**CLEAR**");
        var clear = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.False(clear.CanApply);
        Assert.Contains(clear.Rows, entry => entry.IsError && entry.Message.Contains("primary category"));
        Set(sheet, row, "Category Id", tag.ToString(CultureInfo.InvariantCulture));
        var duplicate = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.False(duplicate.CanApply);
        Assert.Contains(duplicate.Rows, entry => entry.IsError && entry.Message.Contains("additional category tag"));
        Assert.Equal((long)primary, Convert.ToInt64(Scalar(test, "SELECT category_id FROM products WHERE id = " + id + ";")));
        Assert.Equal(1L, Count(test, "product_category_tags WHERE product_id = " + id));
        Assert.Equal(0L, Count(test, "audit_logs WHERE action = 'workbook_update'"));
    }

    [Fact]
    public void BulkCategoryClearWithoutTagsSucceedsAndIsAudited()
    {
        using var test = new TestDatabase();
        var id = TestData.AddProduct(test);
        var primary = Convert.ToInt32(Scalar(test, "SELECT id FROM categories WHERE active = 1 ORDER BY id LIMIT 1;"));
        Execute(test, $"UPDATE products SET category_id = {primary} WHERE id = {id};");
        var workbook = Download(test);
        var sheet = workbook.Sheet("Products")!;
        Set(sheet, RowWithId(sheet, id), "Category Id", "**CLEAR**");
        var service = Workbooks(test);
        var preview = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        var applied = service.ApplyBulk(TestData.Owner, preview);
        Assert.True(applied.Ok, applied.Error);
        Assert.Null(Scalar(test, "SELECT category_id FROM products WHERE id = " + id + ";"));
        Assert.Equal(1L, Count(test, "audit_logs WHERE action = 'workbook_update'"));
    }

    [Fact]
    public void BulkCategoryClearRechecksTagsAddedAfterPreview()
    {
        using var test = new TestDatabase();
        var id = TestData.AddProduct(test);
        var primary = Convert.ToInt32(Scalar(test, "SELECT id FROM categories WHERE active = 1 ORDER BY id LIMIT 1;"));
        var tag = Convert.ToInt32(Scalar(test, "SELECT id FROM categories WHERE active = 1 ORDER BY id LIMIT 1 OFFSET 1;"));
        Execute(test, $"UPDATE products SET category_id = {primary} WHERE id = {id};");
        var workbook = Download(test);
        var sheet = workbook.Sheet("Products")!;
        Set(sheet, RowWithId(sheet, id), "Category Id", "**CLEAR**");
        var service = Workbooks(test);
        var preview = service.PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.True(preview.CanApply, preview.SummaryText);
        // Simulate a tag appearing after preview without changing the exported product columns.
        Execute(test, $"INSERT INTO product_category_tags(product_id, category_id) VALUES({id}, {tag});");
        var applied = service.ApplyBulk(TestData.Owner, preview);
        Assert.False(applied.Ok);
        Assert.Contains("primary category", applied.Error ?? string.Empty);
        Assert.Equal((long)primary, Convert.ToInt64(Scalar(test, "SELECT category_id FROM products WHERE id = " + id + ";")));
        Assert.Equal(1L, Count(test, "product_category_tags WHERE product_id = " + id));
        Assert.Equal(0L, Count(test, "audit_logs WHERE action = 'workbook_update'"));
    }

    [Fact]
    public void BulkUpdate_CategoryCycleIsRefusedBeforeAnythingIsWritten()
    {
        using var test = new TestDatabase();
        var (parentId, childId) = test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, "INSERT INTO categories(name, active, created_at) VALUES('Parent', 1, '2026-01-01');");
            var parent = (int)test.Database.NextId(connection);
            test.Database.Execute(connection, "INSERT INTO categories(name, parent_id, active, created_at) VALUES('Child', @parent, 1, '2026-01-01');", new { parent });
            return (parent, (int)test.Database.NextId(connection));
        });
        var workbook = Download(test);
        var categories = workbook.Sheet("Categories")!;
        Set(categories, RowWithId(categories, parentId), "Parent Id", childId.ToString(CultureInfo.InvariantCulture));
        Set(categories, RowWithId(categories, childId), "Parent Id", parentId.ToString(CultureInfo.InvariantCulture));

        var preview = Workbooks(test).PreviewBulk(TestData.Owner, XlsxFile.Write(workbook), false).Value!;
        Assert.Contains(preview.Rows, row => row.IsError && row.Message.Contains("cycle"));
        Assert.False(preview.CanApply);
        Assert.Equal(0L, Count(test, "audit_logs WHERE action = 'workbook_update'"));
    }

    // ================================ helpers ================================

    [Fact]
    public void DelegatedWorkbookCannotSmuggleOwnerOnlySettingWithOrdinaryChange()
    {
        using var test = new TestDatabase(); var workbook = Download(test); var settings = workbook.Sheet("Settings")!;
        Set(settings, RowWithKey(settings, "store.name"), "Value", "Synthetic denied workbook shop");
        Set(settings, RowWithKey(settings, "discount.maxPercentManager"), "Value", "25");
        var staff = TestData.Cashier(test); var permissions = TestData.Permissions(test);
        foreach (var module in new[] { Modules.Import, Modules.Settings, Modules.Profit, Modules.PurchaseCost })
            Assert.True(permissions.Set(TestData.Owner, staff.Id, module, true).Ok);
        var service = Workbooks(test); var preview = service.PreviewBulk(staff, XlsxFile.Write(workbook), true);
        Assert.True(preview.Ok, preview.Error); Assert.True(preview.Value!.CanApply, preview.Value.SummaryText);
        var before = test.Settings.GetString("store.name");
        Assert.False(service.ApplyBulk(staff, preview.Value).Ok);
        Assert.Equal(before, test.Settings.GetString("store.name")); test.Settings.Reload();
        Assert.Equal(before, test.Settings.GetString("store.name")); Assert.Equal(20, test.Settings.GetInt("discount.maxPercentManager"));
    }

    [Fact]
    public void WorkbookSettingsRevokedAfterPreviewDeniesWholeFile()
    {
        using var test = new TestDatabase(); var workbook = Download(test); var settings = workbook.Sheet("Settings")!;
        Set(settings, RowWithKey(settings, "store.name"), "Value", "Synthetic revoked workbook shop");
        var staff = TestData.Cashier(test); var permissions = TestData.Permissions(test);
        foreach (var module in new[] { Modules.Import, Modules.Settings, Modules.Profit, Modules.PurchaseCost })
            Assert.True(permissions.Set(TestData.Owner, staff.Id, module, true).Ok);
        var service = Workbooks(test); var preview = service.PreviewBulk(staff, XlsxFile.Write(workbook), true);
        Assert.True(preview.Ok, preview.Error); Assert.True(preview.Value!.CanApply, preview.Value.SummaryText);
        var before = test.Settings.GetString("store.name"); Assert.True(permissions.Set(TestData.Owner, staff.Id, Modules.Settings, false).Ok);
        Assert.False(service.ApplyBulk(staff, preview.Value).Ok); test.Settings.Reload(); Assert.Equal(before, test.Settings.GetString("store.name"));
    }

    private static ImportService Imports(TestDatabase test) =>
        new(test.Database, test.Audit, new PermissionService(test.Database, test.Log, test.Audit), test.Log, test.Settings);

    private static WorkbookService Workbooks(TestDatabase test) =>
        new(test.Database, test.Audit, new PermissionService(test.Database, test.Log, test.Audit),
            test.Settings, test.Log, Imports(test));

    private static XlsxWorkbook Download(TestDatabase test)
    {
        var result = Workbooks(test).ExportAll(TestData.Owner);
        Assert.True(result.Ok, result.Error);
        return XlsxFile.Read(result.Value!);
    }

    private static int RowWithId(XlsxSheet sheet, int id) => RowWithKey(sheet, id.ToString(CultureInfo.InvariantCulture));

    private static int RowWithKey(XlsxSheet sheet, string key)
    {
        var column = sheet.Rows[0].FindIndex(value => value is "Id" or "Key");
        for (var index = 1; index < sheet.Rows.Count; index++)
        {
            if (Cell(sheet, index, sheet.Rows[0][column]) == key)
            {
                return index;
            }
        }

        throw new InvalidOperationException("No workbook row for " + key + " in " + sheet.Name);
    }

    private static string Cell(XlsxSheet sheet, int row, string heading)
    {
        var column = sheet.Rows[0].IndexOf(heading);
        Assert.True(column >= 0, heading + " is not a column in " + sheet.Name);
        return row < sheet.Rows.Count && column < sheet.Rows[row].Count ? sheet.Rows[row][column] : string.Empty;
    }

    private static void Set(XlsxSheet sheet, int row, string heading, string value)
    {
        var column = sheet.Rows[0].IndexOf(heading);
        Assert.True(column >= 0, heading + " is not a column in " + sheet.Name);
        while (sheet.Rows[row].Count <= column)
        {
            sheet.Rows[row].Add(string.Empty);
        }

        sheet.Rows[row][column] = value;
    }

    private static XDocument Load(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        return XDocument.Load(stream);
    }

    private static void Replace(ZipArchive zip, string path, XDocument document)
    {
        zip.GetEntry(path)?.Delete();
        var entry = zip.CreateEntry(path);
        using var stream = entry.Open();
        document.Save(stream);
    }

    private static long Count(TestDatabase test, string fromWhere) =>
        test.Database.Tx(connection => Convert.ToInt64(
            test.Database.Scalar(connection, "SELECT COUNT(1) FROM " + fromWhere + ";") ?? 0L));

    private static object? Scalar(TestDatabase test, string sql) =>
        test.Database.Tx(connection => test.Database.Scalar(connection, sql));

    private static void Execute(TestDatabase test, string sql) =>
        test.Database.Tx(connection => test.Database.Execute(connection, sql));
}
