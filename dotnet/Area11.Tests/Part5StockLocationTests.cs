using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Disposable synthetic regressions for Part 5 stock-location allocation.</summary>
public sealed class Part5StockLocationTests
{
    private static PhysicalAuditService Audit(TestDatabase test) => new(test.Database, test.Audit,
        test.Settings, TestData.Permissions(test), test.Log);

    private static (int ProductId, int BatchId, int BinId, int LocationId) Assigned(TestDatabase test,
        double assigned = 4)
    {
        var productId = TestData.AddProduct(test, batchQty: 10, name: "Part5 synthetic");
        var audit = Audit(test);
        Assert.True(audit.CreateCabinet(TestData.Owner, "Part5 cabinet", 1, 1).Ok);
        var cabinetId = test.Database.Read(connection => test.Database.QuerySingle<int>(connection,
            "SELECT id FROM physical_audit_cabinets WHERE name='Part5 cabinet';"));
        Assert.True(audit.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        return test.Database.Tx(connection =>
        {
            var batchId = test.Database.QuerySingle<int>(connection,
                "SELECT id FROM batches WHERE product_id=@productId;", new { productId });
            var binId = test.Database.QuerySingle<int>(connection,
                "SELECT id FROM physical_audit_bins WHERE cabinet_id=@cabinetId;", new { cabinetId });
            var at = Clock.Now();
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_locations(bin_id,batch_id,book_qty_base,assigned_qty_base,active,created_at,updated_at)
VALUES(@binId,@batchId,@assigned,@assigned,1,@at,@at);",
                new { binId, batchId, assigned, at });
            var locationId = (int)test.Database.NextId(connection);
            return (productId, batchId, binId, locationId);
        });
    }

    private static double Scalar(TestDatabase test, string sql) => test.Database.Read(connection =>
        test.Database.QuerySingle<double>(connection, sql));

    private static int Count(TestDatabase test, string sql) => test.Database.Read(connection =>
        test.Database.QuerySingle<int>(connection, sql));

    private static SaleResult Sale(TestDatabase test, int productId, double quantity, int? binId)
    {
        var result = TestData.Sales(test).Create(new SaleInput
        {
            CustomerId = TestData.AddCreditCustomer(test),
            PaymentMethod = "credit",
            RetailDiscountConfirmed = true,
            Lines = new List<SaleLineInput>
            {
                new() { ProductId = productId, Unit = "base", Quantity = quantity, BinId = binId }
            }
        }, TestData.Owner);
        Assert.True(result.Ok, result.Error);
        return result.Value!;
    }

    [Fact]
    public void SalesAllocateAnExplicitBinThenExplicitUnassigned()
    {
        using var test = new TestDatabase();
        var (productId, batchId, binId, locationId) = Assigned(test);

        var first = Sale(test, productId, 3, binId);
        Assert.Equal(7d, Scalar(test, "SELECT qty_base FROM batches WHERE id=" + batchId));
        Assert.Equal(1d, Scalar(test, $"SELECT assigned_qty_base FROM physical_audit_locations WHERE id={locationId}"));
        Assert.Equal(10d, Scalar(test, $"SELECT before_total_stock_base FROM transaction_stock_allocations WHERE document_type='sale' AND document_id={first.SaleId}"));
        Assert.Equal(7d, Scalar(test, $"SELECT after_total_stock_base FROM transaction_stock_allocations WHERE document_type='sale' AND document_id={first.SaleId}"));
        Assert.Equal(4d, Scalar(test, $"SELECT before_qty_base FROM transaction_stock_allocations WHERE document_type='sale' AND document_id={first.SaleId}"));
        Assert.Equal(1d, Scalar(test, $"SELECT after_qty_base FROM transaction_stock_allocations WHERE document_type='sale' AND document_id={first.SaleId}"));

        var second = Sale(test, productId, 2, binId: 0);
        Assert.Equal(5d, Scalar(test, "SELECT qty_base FROM batches WHERE id=" + batchId));
        Assert.Equal(1d, Scalar(test, $"SELECT assigned_qty_base FROM physical_audit_locations WHERE id={locationId}"));
        Assert.Equal(1, Count(test, $"SELECT COUNT(*) FROM sale_items WHERE sale_id={second.SaleId} AND bin_id IS NULL;"));
        Assert.Equal(1, Count(test, $"SELECT COUNT(*) FROM transaction_stock_allocations WHERE document_type='sale' AND document_id={second.SaleId} AND bin_id IS NULL;"));
        Assert.Equal(6d, Scalar(test, $"SELECT before_unassigned_base FROM transaction_stock_allocations WHERE document_type='sale' AND document_id={second.SaleId}"));
        Assert.Equal(4d, Scalar(test, $"SELECT after_unassigned_base FROM transaction_stock_allocations WHERE document_type='sale' AND document_id={second.SaleId}"));
        Assert.Equal(2, Count(test, "SELECT COUNT(*) FROM transaction_stock_allocations;"));
    }

    [Fact]
    public void PurchasesCreateBinOrUnassignedEvidenceWithoutChangingOtherBatches()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test, batchQty: 0, name: "Part5 incoming");
        var audit = Audit(test);
        Assert.True(audit.CreateCabinet(TestData.Owner, "Part5 purchase cabinet", 1, 1).Ok);
        var cabinetId = test.Database.Read(connection => test.Database.QuerySingle<int>(connection,
            "SELECT id FROM physical_audit_cabinets WHERE name='Part5 purchase cabinet';"));
        Assert.True(audit.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        var binId = test.Database.Read(connection => test.Database.QuerySingle<int>(connection,
            "SELECT id FROM physical_audit_bins WHERE cabinet_id=@id;", new { id = cabinetId }));
        var supplierId = TestData.AddSupplier(test);

        var purchases = TestData.Purchases(test);
        var first = purchases.Create(new PurchaseInput
        {
            SupplierId = supplierId, PaidMethod = "credit",
            Lines = new List<PurchaseLineInput>
            {
                new() { ProductId = productId, Unit = "base", Quantity = 2, BinId = binId,
                    BatchNo = "PART5-BIN", Expiry = "2027-06-30", CostPaisa = 1000, RetailPaisa = 2000 }
            }
        }, TestData.Owner);
        Assert.True(first.Ok, first.Error);
        Assert.DoesNotContain(first.Value!.Warnings,
            warning => warning.Contains("no cabinet/bin", StringComparison.OrdinalIgnoreCase));
        var firstPurchaseId = first.Value!.PurchaseId;
        var firstBatchId = test.Database.Read(connection => test.Database.QuerySingle<int>(connection,
            "SELECT batch_id FROM purchase_items WHERE purchase_id=@id;", new { id = firstPurchaseId }));
        Assert.Equal(2d, Scalar(test, "SELECT qty_base FROM batches WHERE id=" + firstBatchId));
        Assert.Equal(2d, Scalar(test, "SELECT assigned_qty_base FROM physical_audit_locations WHERE batch_id=" + firstBatchId));
        Assert.Equal(0d, Scalar(test, "SELECT book_qty_base FROM physical_audit_locations WHERE batch_id=" + firstBatchId));
        Assert.Equal(1, Count(test, $"SELECT COUNT(*) FROM transaction_stock_allocations WHERE document_type='purchase' AND document_id={firstPurchaseId} AND bin_id={binId} AND after_unassigned_base=0;"));

        var second = purchases.Create(new PurchaseInput
        {
            SupplierId = supplierId, PaidMethod = "credit",
            Lines = new List<PurchaseLineInput>
            {
                new() { ProductId = productId, Unit = "base", Quantity = 3, BinId = 0,
                    BatchNo = "PART5-UNASSIGNED", Expiry = "2027-06-30", CostPaisa = 1000, RetailPaisa = 2000 }
            }
        }, TestData.Owner);
        Assert.True(second.Ok, second.Error);
        Assert.Contains(second.Value!.Warnings,
            warning => warning.Contains("Unassigned", StringComparison.OrdinalIgnoreCase));
        var secondPurchaseId = second.Value!.PurchaseId;
        var secondBatchId = test.Database.Read(connection => test.Database.QuerySingle<int>(connection,
            "SELECT batch_id FROM purchase_items WHERE purchase_id=@id;", new { id = secondPurchaseId }));
        Assert.Equal(3d, Scalar(test, "SELECT qty_base FROM batches WHERE id=" + secondBatchId));
        Assert.Equal(0, Count(test, "SELECT COUNT(*) FROM physical_audit_locations WHERE batch_id=" + secondBatchId));
        Assert.Equal(1, Count(test, $"SELECT COUNT(*) FROM transaction_stock_allocations WHERE document_type='purchase' AND document_id={secondPurchaseId} AND bin_id IS NULL AND after_unassigned_base=3;"));
        Assert.Equal(2d, Scalar(test, "SELECT qty_base FROM batches WHERE id=" + firstBatchId));
    }

    [Fact]
    public void RequestedBinSkipsAZeroQuantityBatchAndUsesTheBatchThatHoldsStock()
    {
        using var test = new TestDatabase();
        var (productId, firstBatchId, binId, firstLocationId) = Assigned(test, assigned: 0);
        var earlierBatchId = test.Database.Tx(connection =>
        {
            var at = Clock.Now();
            test.Database.Execute(connection, @"
INSERT INTO batches(product_id,batch_no,expiry_date,expiry_ym,qty_base,cost_paisa,retail_paisa,is_sample,active,created_at)
VALUES(@productId,'B-EARLIER','2027-01-01','2027-01',5,20000,30000,0,1,@at);",
                new { productId, at });
            var batchId = (int)test.Database.NextId(connection);
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_locations(bin_id,batch_id,book_qty_base,assigned_qty_base,active,created_at,updated_at)
VALUES(@binId,@batchId,5,5,1,@at,@at);", new { binId, batchId, at });
            return batchId;
        });

        var sale = Sale(test, productId, 2, binId);

        Assert.Equal(1, Count(test, $"SELECT COUNT(*) FROM sale_items WHERE sale_id={sale.SaleId} AND batch_id={earlierBatchId} AND bin_id={binId};"));
        Assert.Equal(10d, Scalar(test, "SELECT qty_base FROM batches WHERE id=" + firstBatchId));
        Assert.Equal(0d, Scalar(test, $"SELECT assigned_qty_base FROM physical_audit_locations WHERE id={firstLocationId}"));
        Assert.Equal(3d, Scalar(test, "SELECT qty_base FROM batches WHERE id=" + earlierBatchId));
        Assert.Equal(3d, Scalar(test, "SELECT assigned_qty_base FROM physical_audit_locations WHERE batch_id=" + earlierBatchId));
    }

    [Fact]
    public void OpenAuditMovementChangesExpectedButNotTheSnapshotOrCount()
    {
        using var test = new TestDatabase();
        var (productId, batchId, binId, locationId) = Assigned(test);
        var audit = Audit(test);
        var run = audit.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = Clock.Today() });
        Assert.True(run.Ok, run.Error);

        Sale(test, productId, 3, binId);

        Assert.Equal(1d, Scalar(test, $"SELECT expected_qty_base FROM physical_audit_run_items WHERE run_id={run.Value!.Id} AND location_id={locationId}"));
        Assert.Equal(4d, Scalar(test, $"SELECT book_qty_base FROM physical_audit_run_items WHERE run_id={run.Value.Id} AND location_id={locationId}"));
        Assert.Equal(6d, Scalar(test, $"SELECT expected_qty_base FROM physical_audit_run_unassigned WHERE run_id={run.Value.Id} AND batch_id={batchId}"));
        Assert.Equal(-3d, Scalar(test, $"SELECT qty_base FROM physical_audit_movements WHERE run_id={run.Value.Id} AND batch_id={batchId}"));
        Assert.Equal(0, Count(test, $"SELECT COUNT(*) FROM physical_audit_run_items WHERE run_id={run.Value.Id} AND counted_qty_base IS NOT NULL;"));
    }

    [Fact]
    public void ManualUnassignRequiresPreviewAndConfirmationAndPreservesTotal()
    {
        using var test = new TestDatabase();
        var (_, batchId, _, locationId) = Assigned(test);
        var service = new LocationManagementService(test.Database, test.Audit, test.Log);
        var input = new ManualUnassignInput
        {
            Reason = "Synthetic count correction",
            Lines = new List<ManualUnassignLineInput>
            {
                new() { LocationId = locationId, QuantityBase = 2, ExpectedQtyBase = 4 }
            }
        };
        var spoofedOwner = new User { Id = 999999, Name = "Not an owner", Role = "owner", Active = true };
        Assert.False(service.Preview(spoofedOwner, input).Ok);
        var preview = service.Preview(TestData.Owner, input);
        Assert.True(preview.Ok, preview.Error);
        Assert.Equal(2d, preview.Value!.Lines.Single().UnassignQtyBase);
        Assert.Equal(2d, preview.Value.Lines.Single().RemainingQtyBase);
        Assert.False(service.Execute(TestData.Owner, new ManualUnassignInput
        {
            Reason = input.Reason, Lines = input.Lines, Confirm = false
        }).Ok);
        var saved = service.Execute(TestData.Owner, new ManualUnassignInput
        {
            Reason = input.Reason, Lines = input.Lines, Confirm = true
        });
        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(10d, Scalar(test, "SELECT qty_base FROM batches WHERE id=" + batchId));
        Assert.Equal(2d, Scalar(test, $"SELECT assigned_qty_base FROM physical_audit_locations WHERE id={locationId}"));
        Assert.Equal(8d, Scalar(test, $"SELECT qty_base-assigned_qty_base FROM batches b JOIN physical_audit_locations l ON l.batch_id=b.id WHERE b.id={batchId} AND l.id={locationId};"));

        var run = Audit(test).StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = Clock.Today() });
        Assert.True(run.Ok, run.Error);
        var blocked = service.Execute(TestData.Owner, new ManualUnassignInput
        {
            Reason = input.Reason, Confirm = true,
            Lines = new List<ManualUnassignLineInput>
            {
                new() { LocationId = locationId, QuantityBase = 1, ExpectedQtyBase = 2 }
            }
        });
        Assert.False(blocked.Ok);
        Assert.Contains("audit", blocked.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2d, Scalar(test, $"SELECT assigned_qty_base FROM physical_audit_locations WHERE id={locationId}"));
    }
}
