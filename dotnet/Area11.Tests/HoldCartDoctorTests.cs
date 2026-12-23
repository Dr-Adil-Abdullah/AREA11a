using System.IO;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Doctor attribution must survive parking, resume, and the recovery draft.</summary>
public sealed class HoldCartDoctorTests
{
    [Fact]
    public void FreshInstall_KeepsDoctorOnHeldCartAndRecoveryDraft()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var doctor = TestData.AddCustomer(test, name: "Dr. Fresh", category: "doctor");
        var holds = TestData.Holds(test);

        var held = holds.Hold(TestData.Cart(product, doctorId: doctor), TestData.Owner);
        Assert.True(held.Ok, held.Error);

        using (var connection = test.Database.Open())
        {
            Assert.Equal(doctor, test.Database.QuerySingle<int?>(connection,
                "SELECT doctor_id FROM held_carts WHERE code = @code;", new { code = held.Value }));
        }

        var cartId = holds.List(TestData.Owner).Value!.Single().Id;
        var resumed = holds.Resume(TestData.Owner, cartId);
        Assert.True(resumed.Ok, resumed.Error);
        Assert.Equal(doctor, resumed.Value!.DoctorId);

        var opened = TestData.Drafts(test).OpenSale(TestData.Owner, resumed.Value.RecoveryDraftId);
        Assert.True(opened.Ok, opened.Error);
        Assert.Equal(doctor, opened.Value!.DoctorId);
    }

    [Fact]
    public void UpgradeFrom065WithoutDoctorColumn_AddsItAndAllowsADoctorCart()
    {
        using var fixture = new UpgradeFixture(existingDoctorColumn: false, heldCartHasDoctor: false);

        Assert.Equal(1L, fixture.Database.Read(connection => Convert.ToInt64(fixture.Database.Scalar(connection,
            "SELECT COUNT(1) FROM pragma_table_info('held_carts') WHERE name = 'doctor_id';"))));

        // The pre-upgrade cart is still there; a newly parked cart can carry its Doctor too.
        Assert.Equal("H-OLD", fixture.Services.Holds.List(TestData.Owner).Value!.Single(row => row.Id == fixture.HeldCartId).Code);
        var held = fixture.Services.Holds.Hold(
            TestData.Cart(fixture.ProductId, doctorId: fixture.DoctorId), TestData.Owner);
        Assert.True(held.Ok, held.Error);
        var cartId = fixture.Services.Holds.List(TestData.Owner).Value!
            .Single(row => row.Code == held.Value).Id;
        var resumed = fixture.Services.Holds.Resume(TestData.Owner, cartId);
        Assert.True(resumed.Ok, resumed.Error);
        Assert.Equal(fixture.DoctorId, resumed.Value!.DoctorId);
    }

    [Fact]
    public void UpgradeFrom065WithDoctorColumn_PreservesHeldDoctorAndRecoveryDraft()
    {
        using var fixture = new UpgradeFixture(existingDoctorColumn: true, heldCartHasDoctor: true);

        Assert.Equal(fixture.DoctorId, fixture.Database.Read(connection =>
            fixture.Database.QuerySingle<int?>(connection,
                "SELECT doctor_id FROM held_carts WHERE id = @id;", new { id = fixture.HeldCartId })));

        var resumed = fixture.Services.Holds.Resume(TestData.Owner, fixture.HeldCartId);
        Assert.True(resumed.Ok, resumed.Error);
        Assert.Equal(fixture.DoctorId, resumed.Value!.DoctorId);

        var opened = fixture.Services.Drafts.OpenSale(TestData.Owner, resumed.Value.RecoveryDraftId);
        Assert.True(opened.Ok, opened.Error);
        Assert.Equal(fixture.DoctorId, opened.Value!.DoctorId);
    }

    private sealed class UpgradeFixture : IDisposable
    {
        private readonly string _folder;

        public UpgradeFixture(bool existingDoctorColumn, bool heldCartHasDoctor)
        {
            _folder = Path.Combine(Path.GetTempPath(), "area11-doctor-migration-test", Guid.NewGuid().ToString("N"));
            var legacyFolder = Path.Combine(_folder, "legacy");
            Directory.CreateDirectory(legacyFolder);

            var allFiles = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
                .OrderBy(file => Path.GetFileName(file), StringComparer.Ordinal).ToArray();
            var legacyFiles = allFiles
                .Where(file => string.CompareOrdinal(Path.GetFileName(file), "066_") < 0).ToArray();
            foreach (var source in legacyFiles)
                File.Copy(source, Path.Combine(legacyFolder, Path.GetFileName(source)));

            Database = new Database(Path.Combine(_folder, "upgrade.db"), pooling: false, durable: false);
            Log = new LogService(Path.Combine(_folder, "logs"));
            var runner = new MigrationRunner(Database, Log);
            runner.ApplyPending(legacyFolder);

            if (existingDoctorColumn)
            {
                // This is the earlier 065 shape: its applied migration already added the column.
                Database.Tx(connection => Database.Execute(connection,
                    "ALTER TABLE held_carts ADD COLUMN doctor_id INTEGER REFERENCES customers(id);"));
            }

            SeedOwner();
            SeedCart(existingDoctorColumn, heldCartHasDoctor);

            Assert.Equal(allFiles.Length - legacyFiles.Length, runner.ApplyPending(TestDatabase.MigrationsFolder));
            Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));
            Services = new ServiceBundle(Database, Log);
        }

        public Database Database { get; }
        public LogService Log { get; }
        public ServiceBundle Services { get; }
        public int ProductId { get; private set; }
        public int DoctorId { get; private set; }
        public int HeldCartId { get; private set; }

        private void SeedOwner() => new SeedService(Database, Log).Seed();

        private void SeedCart(bool existingDoctorColumn, bool heldCartHasDoctor)
        {
            Database.Tx(connection =>
            {
                Database.Execute(connection, @"
INSERT INTO customers(name, phone, category, credit_limit_paisa, balance_paisa, loyalty_points, active, created_at)
VALUES('Dr. Upgrade', NULL, 'doctor', 0, 0, 0, 1, '2026-01-01 09:00:00');");
                DoctorId = (int)Database.NextId(connection);

                Database.Execute(connection, @"
INSERT INTO products(name, base_unit, box_strips, strip_tablets, cost_paisa, retail_paisa,
                     vip_paisa, doctor_paisa, reorder_level, active, created_at, updated_at)
VALUES('Upgrade Medicine', 'tablet', 2, 10, 500, 3000, 0, 0, 10, 1,
       '2026-01-01 09:00:00', '2026-01-01 09:00:00');");
                ProductId = (int)Database.NextId(connection);
                Database.Execute(connection, @"
INSERT INTO batches(product_id, batch_no, expiry_date, expiry_ym, qty_base, cost_paisa, retail_paisa,
                    is_sample, active, created_at)
VALUES(@productId, 'UP-1', '2099-06-30', '2099-06', 100, 500, 3000, 0, 1, '2026-01-01 09:00:00');",
                    new { productId = ProductId });

                if (heldCartHasDoctor)
                {
                    if (!existingDoctorColumn) throw new InvalidOperationException("The legacy fixture needs its Doctor column.");
                    Database.Execute(connection, @"
INSERT INTO held_carts(code, created_at, updated_at, user_id, customer_id, doctor_id, discount_percent,
                       note, total_paisa, items_count, status, discount_basis, extra_discount_paisa)
VALUES('H-OLD', '2026-01-01 10:00:00', '2026-01-01 10:00:00', 1, NULL, @doctorId, 0,
       NULL, 3000, 1, 'held', 'profit', 0);", new { doctorId = DoctorId });
                }
                else
                {
                    Database.Execute(connection, @"
INSERT INTO held_carts(code, created_at, updated_at, user_id, customer_id, discount_percent,
                       note, total_paisa, items_count, status, discount_basis, extra_discount_paisa)
VALUES('H-OLD', '2026-01-01 10:00:00', '2026-01-01 10:00:00', 1, NULL, 0,
       NULL, 3000, 1, 'held', 'profit', 0);");
                }

                HeldCartId = (int)Database.NextId(connection);
                Database.Execute(connection, @"
INSERT INTO held_cart_items(cart_id, product_id, name_snapshot, unit, quantity, unit_price_paisa,
                            position, pricing_mode, discount_basis, discount_percent)
VALUES(@cartId, @productId, 'Upgrade Medicine', 'base', 1, 3000, 0, 'normal', 'profit', 0);",
                    new { cartId = HeldCartId, productId = ProductId });
            });
        }

        public void Dispose()
        {
            try { Directory.Delete(_folder, recursive: true); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }

    private sealed class ServiceBundle
    {
        public ServiceBundle(Database database, LogService log)
        {
            var audit = new AuditService(database, log);
            var permissions = new PermissionService(database, log, audit);
            var settings = new SettingsService(database, audit, log, permissions);
            settings.EnsureDefaults();
            settings.Reload();
            var numbering = new NumberingService(settings);
            var sales = new SaleService(database, audit, numbering, settings, permissions, log);
            var purchases = new PurchaseService(database, audit, numbering, settings, permissions, log);
            Holds = new HoldCartService(database, audit, numbering, permissions, sales, log);
            Drafts = new DraftService(database, audit, sales, purchases, permissions, log);
        }

        public HoldCartService Holds { get; }
        public DraftService Drafts { get; }
    }
}
