using Area11.Core.Data;
using Area11.Core.Services;
using Area11.Core.Utils;
using System.IO;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The schema port is the highest-risk piece (an existing area11.db must open unchanged), so it
/// gets its own tests: every migration, the ledger, the settings seed and the first login.
/// </summary>
public sealed class MigrationTests
{
    [Fact]
    public void AllMigrations_AreRecordedOnce()
    {
        using var test = new TestDatabase();

        // The expected number is the number of .sql files, so adding a migration never breaks this
        // test and never needs a number typed by hand (15 was hard-coded here and went stale).
        var files = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
            // GetFileNameWithoutExtension is annotated `string?`; a path that exists always has a
            // name, so the empty string keeps the list non-nullable and the build warning-free.
            .Select(path => Path.GetFileNameWithoutExtension(path) ?? string.Empty)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        using var connection = test.Database.Open();
        var recorded = test.Database.Query<string>(connection, "SELECT id FROM _migrations;")
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(files, recorded);
        Assert.Equal(files.Count, recorded.Distinct().Count());
        LegacyAlertIdentityMigration_PreservesRowsAndMarksOldSemantics();
    }

    private static void LegacyAlertIdentityMigration_PreservesRowsAndMarksOldSemantics()
    {
        var folder = Path.Combine(Path.GetTempPath(), "area11-legacy-alert-migration", Guid.NewGuid().ToString("N"));
        var beforeFolder = Path.Combine(folder, "before-058");
        Directory.CreateDirectory(beforeFolder);

        var migrations = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
            .OrderBy(path => Path.GetFileName(path) ?? string.Empty, StringComparer.Ordinal).ToArray();
        var before = migrations.Where(path => string.CompareOrdinal(
            Path.GetFileName(path), "058_alert_legacy_identity_markers.sql") < 0).ToArray();
        foreach (var source in before)
        {
            var name = Path.GetFileName(source) ?? throw new InvalidOperationException("A migration file has no name.");
            File.Copy(source, Path.Combine(beforeFolder, name));
        }

        try
        {
            var database = new Database(Path.Combine(folder, "legacy.db"), pooling: false, durable: false);
            var log = new LogService(Path.Combine(folder, "logs"));
            var runner = new MigrationRunner(database, log);
            Assert.Equal(before.Length, runner.ApplyPending(beforeFolder));

            database.Tx(connection =>
            {
                database.Execute(connection, @"
INSERT INTO alert_dismissals(alert_key, alert_type, entity_id, reason, user_name, created_at)
VALUES('lowstock:2', 'lowstock', 2, 'old low-stock count', 'Owner', '2026-11-29 10:00:00'),
      ('quarantine:9', 'quarantine', 9, 'old return id', 'Owner', '2026-11-29 10:01:00'),
      ('expired:4', 'expired', 4, 'old expired group', 'Owner', '2026-11-29 10:02:00'),
      ('expiry_soon:3', 'expiry_soon', 3, 'old near group', 'Owner', '2026-11-29 10:03:00'),
      ('supplier_cutoff:7', 'supplier_cutoff', 7, 'old batch cutoff', 'Owner', '2026-11-29 10:04:00');");
            });

            Assert.Equal(migrations.Length - before.Length, runner.ApplyPending(TestDatabase.MigrationsFolder));
            using var migrated = database.Open();
            Assert.Equal(new[]
            {
                "expired_group:3", "expiry_legacy:4", "lowstock_group:1", "quarantine_return:2",
                "supplier_cutoff_batch:5"
            }, database.Query<string>(migrated,
                "SELECT identity_kind || ':' || dismissal_id FROM alert_dismissal_legacy_identity ORDER BY identity_kind;"));
            Assert.Equal(new[]
            {
                "1|lowstock:2|lowstock|2|old low-stock count|Owner|2026-11-29 10:00:00||",
                "2|quarantine:9|quarantine|9|old return id|Owner|2026-11-29 10:01:00||",
                "3|expired:4|expired|4|old expired group|Owner|2026-11-29 10:02:00||",
                "4|expiry_soon:3|expiry_soon|3|old near group|Owner|2026-11-29 10:03:00||",
                "5|supplier_cutoff:7|supplier_cutoff|7|old batch cutoff|Owner|2026-11-29 10:04:00||"
            }, database.Query<string>(migrated, @"
SELECT id || '|' || alert_key || '|' || alert_type || '|' || entity_id || '|' || reason || '|'
       || user_name || '|' || created_at || '|' || IFNULL(restored_at, '') || '|' || IFNULL(snooze_until, '')
FROM alert_dismissals ORDER BY id;"));
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }

    [Fact]
    public void CoreTables_Exist()
    {
        using var test = new TestDatabase();
        using var connection = test.Database.Open();

        foreach (var table in new[]
                 {
                     "settings", "users", "products", "batches", "sales", "sale_items", "purchases",
                     "suppliers", "customers", "payments", "stock_movements", "shifts", "sale_returns",
                     "provisional_returns", "provisional_return_allocations", "supplier_returns", "stock_takes", "audit_logs",
                     "alert_dismissals", "alert_dismissal_legacy_identity", "user_permissions", "photos", "units", "product_category_tags",
                     "form_field_definitions", "document_drafts", "generic_formulas", "brands", "shift_discrepancies",
                     "shift_handover_acceptances", "_migrations"
                 })
        {
            var exists = Convert.ToInt64(test.Database.Scalar(connection,
                "SELECT COUNT(1) FROM sqlite_master WHERE type = 'table' AND name = @name;",
                new { name = table }) ?? 0L);

            Assert.True(exists > 0, $"Table '{table}' is missing.");
        }
    }

    [Fact]
    public void PartnerContactAndPlaceIdentityMigration_PreservesLegacyDataAndBackfillsOpaqueIds()
    {
        var folder = Path.Combine(Path.GetTempPath(), "area11-partner-migration", Guid.NewGuid().ToString("N"));
        var legacyFolder = Path.Combine(folder, "before-059");
        Directory.CreateDirectory(legacyFolder);
        var migrations = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
            .OrderBy(path => Path.GetFileName(path) ?? string.Empty, StringComparer.Ordinal).ToArray();
        var before059 = migrations.Where(path => string.CompareOrdinal(
            Path.GetFileName(path), "059_partner_contacts_and_place_external_id.sql") < 0).ToArray();
        foreach (var source in before059)
            File.Copy(source, Path.Combine(legacyFolder, Path.GetFileName(source) ?? string.Empty));

        try
        {
            var database = new Database(Path.Combine(folder, "legacy.db"), pooling: false, durable: false);
            var log = new LogService(Path.Combine(folder, "logs"));
            var runner = new MigrationRunner(database, log);
            Assert.Equal(before059.Length, runner.ApplyPending(legacyFolder));

            // Simulate the legacy state left when a customer area called Lahore predates migration
            // 046: its name check would have skipped the supplier-city seed. Do not give this
            // different kind of place the shared External ID reserved for the supplier starter city.
            database.Tx(connection =>
            {
                database.Execute(connection, @"
DELETE FROM places WHERE name = 'Lahore' COLLATE NOCASE AND type = 'supplier';");
                database.Execute(connection, @"
INSERT INTO places(name, type, active, created_at)
VALUES('Lahore', 'customer', 1, '2026-01-01 09:00:00');");
            });

            var ids = database.Tx(connection =>
            {
                Assert.Equal(0L, Convert.ToInt64(database.Scalar(connection,
                    "SELECT COUNT(1) FROM pragma_table_info('customers') WHERE name IN ('phone2', 'address');") ?? 0L));
                Assert.Equal(0L, Convert.ToInt64(database.Scalar(connection,
                    "SELECT COUNT(1) FROM pragma_table_info('places') WHERE name = 'external_id';") ?? 0L));

                database.Execute(connection, @"
INSERT INTO places(name, type, active, created_at)
VALUES('Legacy Customer Area', 'customer', 1, '2026-01-01 09:00:00');");
                var areaId = (int)database.NextId(connection);
                database.Execute(connection, @"
INSERT INTO places(name, type, active, created_at)
VALUES('Legacy Supplier City', 'supplier', 1, '2026-01-01 09:00:00');");
                var cityId = (int)database.NextId(connection);
                database.Execute(connection, @"
INSERT INTO customers(id, name, phone, category, notes, active, created_at, place_id)
VALUES(101, 'Legacy Customer', '0300-1230000', 'normal', 'Old notes are not a contact address', 1, '2026-01-01', @areaId);",
                    new { areaId });
                database.Execute(connection, @"
INSERT INTO suppliers(id, name, phone, address, active, created_at, place_id)
VALUES(202, 'Legacy Supplier', '042-1230000', 'Old supplier street', 1, '2026-01-01', @cityId);",
                    new { cityId });
                var placeCount = Convert.ToInt32(database.Scalar(connection, "SELECT COUNT(1) FROM places;") ?? 0L);
                return (areaId, cityId, placeCount);
            });

            Assert.Equal(migrations.Length - before059.Length,
                runner.ApplyPending(TestDatabase.MigrationsFolder));
            using (var connection = database.Open())
            {
                Assert.Equal("0300-1230000", database.Scalar(connection,
                    "SELECT phone FROM customers WHERE id = 101;")?.ToString());
                Assert.Equal("Old notes are not a contact address", database.Scalar(connection,
                    "SELECT notes FROM customers WHERE id = 101;")?.ToString());
                Assert.Null(database.Scalar(connection, "SELECT phone2 FROM customers WHERE id = 101;"));
                Assert.Null(database.Scalar(connection, "SELECT address FROM customers WHERE id = 101;"));
                Assert.Equal(ids.areaId, Convert.ToInt32(database.Scalar(connection,
                    "SELECT place_id FROM customers WHERE id = 101;")));
                Assert.Equal("Old supplier street", database.Scalar(connection,
                    "SELECT address FROM suppliers WHERE id = 202;")?.ToString());
                Assert.Equal(ids.cityId, Convert.ToInt32(database.Scalar(connection,
                    "SELECT place_id FROM suppliers WHERE id = 202;")));

                var externalIds = database.Query<string>(connection,
                    "SELECT external_id FROM places ORDER BY id;");
                Assert.Equal(ids.placeCount, externalIds.Count);
                Assert.All(externalIds, externalId => Assert.True(
                    externalId.Length is 32 or 36
                    && externalId.All(character => char.IsAsciiHexDigit(character) || character == '-')));
                Assert.Equal(ids.placeCount, externalIds.Distinct(StringComparer.OrdinalIgnoreCase).Count());
                Assert.Equal("8b964a2e-775b-45d0-9a91-3dfce4f00001", database.Scalar(connection,
                    "SELECT external_id FROM places WHERE name = 'Gujranwala' COLLATE NOCASE AND type = 'supplier';")?.ToString());
                Assert.Matches("^[0-9a-f]{32}$", database.Scalar(connection,
                    "SELECT external_id FROM places WHERE name = 'Lahore' COLLATE NOCASE AND type = 'customer';")?.ToString() ?? string.Empty);
                Assert.All(database.Query<string>(connection, @"
SELECT external_id FROM places WHERE id IN (@areaId, @cityId) ORDER BY id;",
                    new { areaId = ids.areaId, cityId = ids.cityId }),
                    externalId => Assert.Matches("^[0-9a-f]{32}$", externalId));
                Assert.Equal(1L, Convert.ToInt64(database.Scalar(connection, @"
SELECT COUNT(1) FROM sqlite_master WHERE type = 'index' AND name = 'idx_places_external_id';") ?? 0L));
                Assert.Equal(1L, Convert.ToInt64(database.Scalar(connection, @"
SELECT COUNT(1) FROM pragma_index_list('places')
WHERE name = 'idx_places_external_id' AND [unique] = 1;") ?? 0L));
            }

            Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));
            using var afterRerun = database.Open();
            Assert.Equal((long)ids.placeCount, Convert.ToInt64(database.Scalar(afterRerun,
                "SELECT COUNT(DISTINCT external_id) FROM places;") ?? 0L));
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }

    [Fact]
    public void SettingsSeed_ContainsEveryKnownKey()
    {
        using var test = new TestDatabase();
        using var connection = test.Database.Open();

        var rows = Convert.ToInt64(
            test.Database.Scalar(connection, "SELECT COUNT(1) FROM settings;") ?? 0L);

        Assert.Equal((long)SettingsService.KnownKeys.Count, rows);
        Assert.True(SettingsService.KnownKeys.Count >= 70, "The reference catalogue has 70 keys.");
    }

    [Fact]
    public void BackupAutoMigration_TurnsAnUntouchedFalseToTrue()
    {
        // The old shop: the key was seeded false and never presented as a choice, so a stored
        // false is an untouched shop - migration 032 switches it on (owner's word, Nov 2026).
        var folder = Path.Combine(Path.GetTempPath(), "area11-migration-test", Guid.NewGuid().ToString("N"));
        var legacyFolder = Path.Combine(folder, "legacy");
        Directory.CreateDirectory(legacyFolder);

        foreach (var source in Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql"))
        {
            var name = Path.GetFileName(source);

            if (!name.StartsWith("032_", StringComparison.Ordinal))
            {
                File.Copy(source, Path.Combine(legacyFolder, name));
            }
        }

        var path = Path.Combine(folder, "legacy.db");

        try
        {
            var database = new Database(path, pooling: false, durable: false);
            var log = new LogService(Path.Combine(folder, "logs"));
            var runner = new MigrationRunner(database, log);
            runner.ApplyPending(legacyFolder);

            database.Tx(connection =>
            {
                database.Execute(connection, @"
INSERT INTO settings(key, value, updated_at) VALUES('backup.autoEnabled', 'false', '2026-11-01');");
            });

            Assert.Equal(1, runner.ApplyPending(TestDatabase.MigrationsFolder));

            using var connection = database.Open();
            var value = database.Scalar(connection,
                "SELECT value FROM settings WHERE key = 'backup.autoEnabled';")?.ToString();

            Assert.Equal("true", value);
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void OwnerNameMigration_RenamesUntouchedOwnerToAdmin_AndKeepsOwnNames()
    {
        // An untouched shop carries the seed's exact 'Owner'; a shop that already named its
        // owner something of its own keeps that choice (migration 033, owner's word, Nov 2026).
        var folder = Path.Combine(Path.GetTempPath(), "area11-migration-test", Guid.NewGuid().ToString("N"));
        var legacyFolder = Path.Combine(folder, "legacy");
        Directory.CreateDirectory(legacyFolder);

        foreach (var source in Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql"))
        {
            var name = Path.GetFileName(source);

            if (!name.StartsWith("033_", StringComparison.Ordinal))
            {
                File.Copy(source, Path.Combine(legacyFolder, name));
            }
        }

        var path = Path.Combine(folder, "legacy.db");

        try
        {
            var database = new Database(path, pooling: false, durable: false);
            var log = new LogService(Path.Combine(folder, "logs"));
            var runner = new MigrationRunner(database, log);
            runner.ApplyPending(legacyFolder);

            database.Tx(connection =>
            {
                database.Execute(connection, @"
INSERT INTO users(id, name, role, password_hash, active, created_at)
VALUES(1, 'Owner', 'owner', 'hash', 1, '2026-11-01'),
      (2, 'Someone', 'owner', 'hash', 1, '2026-11-01');");
            });

            Assert.Equal(1, runner.ApplyPending(TestDatabase.MigrationsFolder));

            using var connection = database.Open();
            var names = database.Query<string>(connection, "SELECT name FROM users ORDER BY id;");

            Assert.Equal(new[] { "admin", "Someone" }, names);
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void OwnerNameMigration_StopsWhenAnotherAdminAlreadyExists()
    {
        // Two admins would make every sign-in a guess, so the rename refuses and the shop keeps
        // working exactly as before - the owner renames one of them by hand instead.
        var folder = Path.Combine(Path.GetTempPath(), "area11-migration-test", Guid.NewGuid().ToString("N"));
        var legacyFolder = Path.Combine(folder, "legacy");
        Directory.CreateDirectory(legacyFolder);

        foreach (var source in Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql"))
        {
            var name = Path.GetFileName(source);

            if (!name.StartsWith("033_", StringComparison.Ordinal))
            {
                File.Copy(source, Path.Combine(legacyFolder, name));
            }
        }

        var path = Path.Combine(folder, "legacy.db");

        try
        {
            var database = new Database(path, pooling: false, durable: false);
            var log = new LogService(Path.Combine(folder, "logs"));
            var runner = new MigrationRunner(database, log);
            runner.ApplyPending(legacyFolder);

            database.Tx(connection =>
            {
                database.Execute(connection, @"
INSERT INTO users(id, name, role, password_hash, active, created_at)
VALUES(1, 'Owner', 'owner', 'hash', 1, '2026-11-01'),
      (2, 'AdMin', 'cashier', 'hash', 1, '2026-11-01');");
            });

            Assert.Equal(1, runner.ApplyPending(TestDatabase.MigrationsFolder));

            using var connection = database.Open();
            var names = database.Query<string>(connection, "SELECT name FROM users ORDER BY id;");

            Assert.Equal(new[] { "Owner", "AdMin" }, names);
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void FirstStart_AdminAndBlankBothSignInWithArea11()
    {
        using var test = new TestDatabase();
        var auth = new AuthService(test.Database, test.Audit, test.Settings, test.Log);

        var typed = auth.Login("admin", "area11");
        Assert.True(typed.Ok, typed.Error);
        Assert.True(typed.Value!.IsOwner);

        // The old convenience stays: a blank name still means the owner-role account.
        Assert.True(auth.Login(string.Empty, "area11").Ok);
        Assert.False(auth.Login("Owner", "area11").Ok);
    }

    [Fact]
    public void FirstStart_CreatesOwnerAndCategories_AndDefaultLoginWorks()
    {
        using var test = new TestDatabase();

        var auth = new AuthService(test.Database, test.Audit, test.Settings, test.Log);
        var login = auth.Login(string.Empty, "area11");

        Assert.True(login.Ok, login.Error);
        Assert.NotNull(login.Value);
        Assert.True(login.Value!.IsOwner);

        using var connection = test.Database.Open();
        var categories = Convert.ToInt64(
            test.Database.Scalar(connection, "SELECT COUNT(1) FROM categories;") ?? 0L);

        Assert.Equal(5L, categories);
    }

    [Fact]
    public void WrongPassword_IsRejectedAndAudited()
    {
        using var test = new TestDatabase();
        var auth = new AuthService(test.Database, test.Audit, test.Settings, test.Log);

        var login = auth.Login(string.Empty, "definitely-wrong");

        Assert.False(login.Ok);

        using var connection = test.Database.Open();
        var failed = Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM audit_logs WHERE action = 'login_failed';") ?? 0L);

        Assert.Equal(1L, failed);
    }

    [Fact]
    public void Numbering_IssuesSequentialPermanentCodes()
    {
        using var test = new TestDatabase();
        var numbering = new NumberingService(test.Settings);

        var codes = test.Database.Tx(connection => new[]
        {
            numbering.Take(connection, "sale"),
            numbering.Take(connection, "sale")
        });

        Assert.Equal("INV-0001", codes[0]);
        Assert.Equal("INV-0002", codes[1]);
    }

    [Fact]
    public void Audit_OldNew_IsStored()
    {
        using var test = new TestDatabase();

        test.Database.Tx(connection =>
            test.Audit.Record(connection, null, "POS", "test_event", "sales", "1", "5", "-7"));

        using var connection = test.Database.Open();
        var row = test.Database.QuerySingle<AuditRow>(connection,
            "SELECT old_value, new_value FROM audit_logs WHERE action = 'test_event';");

        Assert.NotNull(row);
        Assert.Equal("5", row!.OldValue);
        Assert.Equal("-7", row.NewValue);
    }

    [Fact]
    public void ProvisionalMoneyMigration_BackfillsOldLinesAndPayments()
    {
        var folder = Path.Combine(Path.GetTempPath(), "area11-migration-test", Guid.NewGuid().ToString("N"));
        var legacyFolder = Path.Combine(folder, "legacy");
        Directory.CreateDirectory(legacyFolder);

        var migrationFiles = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
            .OrderBy(file => Path.GetFileName(file), StringComparer.Ordinal).ToArray();
        // A pre-024 shop has the contiguous 001-023 prefix; never include later migrations
        // with missing prerequisites (039's units triggers require 027).
        var legacyFiles = migrationFiles
            .Where(file => string.CompareOrdinal(Path.GetFileName(file), "024_") < 0).ToArray();
        foreach (var source in legacyFiles)
        {
            File.Copy(source, Path.Combine(legacyFolder, Path.GetFileName(source)));
        }

        var path = Path.Combine(folder, "legacy.db");

        try
        {
            var database = new Database(path, pooling: false, durable: false);
            var log = new LogService(Path.Combine(folder, "logs"));
            var runner = new MigrationRunner(database, log);
            Assert.Equal(23, legacyFiles.Length);
            Assert.Equal(23, runner.ApplyPending(legacyFolder));
            using (var legacy = database.Open())
            {
                Assert.Equal(0L, Convert.ToInt64(database.Scalar(legacy,
                    "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name='units';")));
                Assert.Equal(0L, Convert.ToInt64(database.Scalar(legacy,
                    "SELECT COUNT(1) FROM pragma_table_info('provisional_items') WHERE name IN ('refund_paisa', 'cost_paisa_at_return');")));
                Assert.Equal(0L, Convert.ToInt64(database.Scalar(legacy,
                    "SELECT COUNT(1) FROM pragma_table_info('payments') WHERE name='provisional_return_id';")));
            }

            database.Tx(connection =>
            {
                database.Execute(connection, @"
INSERT INTO products(id, name, base_unit, cost_paisa, retail_paisa, created_at, updated_at)
VALUES(1, 'First', 'tablet', 500, 800, '2026-01-01', '2026-01-01'),
      (2, 'Second', 'tablet', 700, 1600, '2026-01-01', '2026-01-01');");
                database.Execute(connection, @"
INSERT INTO batches(id, product_id, batch_no, qty_base, cost_paisa, retail_paisa, created_at)
VALUES(1, 1, 'A', 0, 500, 800, '2026-01-01'),
      (2, 2, 'B', 0, 700, 1600, '2026-01-01');");
                database.Execute(connection, @"
INSERT INTO provisional_returns(id, code, date, refund_paisa, status, cancel_reason, cancelled_at)
VALUES(1, 'PR-0001', '2026-10-20 10:00:00', 10001, 'cancelled', 'typed twice', '2026-10-21 11:00:00');");
                database.Execute(connection, @"
INSERT INTO provisional_items(id, provisional_id, product_id, batch_id, qty_base, qty_entered, unit_entered, created_at)
VALUES(1, 1, 1, 1, 1, 1, 'tablet', '2026-10-20 10:00:00'),
      (2, 1, 2, 2, 2, 2, 'tablet', '2026-10-20 10:00:00');");
            });

            Assert.Equal(migrationFiles.Length - legacyFiles.Length, runner.ApplyPending(TestDatabase.MigrationsFolder));
            Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));

            using var connection = database.Open();
            var expectedIds = migrationFiles.Select(file => Path.GetFileNameWithoutExtension(file) ?? string.Empty).ToArray();
            var recordedIds = database.Query<string>(connection, "SELECT id FROM _migrations ORDER BY id;").ToArray();
            Assert.Equal(expectedIds, recordedIds);
            Assert.Equal("ok", database.Scalar(connection, "PRAGMA integrity_check;")?.ToString());
            Assert.Equal(0L, Convert.ToInt64(database.Scalar(connection,
                "SELECT COUNT(1) FROM pragma_foreign_key_check;")));
            var lines = database.Query<MigrationMoneyRow>(connection,
                "SELECT refund_paisa AS refundPaisa, cost_paisa_at_return AS costPaisa FROM provisional_items ORDER BY id;");
            Assert.Equal(10001L, lines.Sum(row => row.RefundPaisa));
            Assert.Equal(new long[] { 5001, 5000 }, lines.Select(row => row.RefundPaisa));
            Assert.All(lines, row => Assert.True(row.RefundPaisa >= 0));
            Assert.Equal(new long[] { 500, 700 }, lines.Select(row => row.CostPaisa));

            var payment = Assert.Single(database.Query<long>(connection,
                "SELECT amount_paisa FROM payments WHERE provisional_return_id = 1;"));
            Assert.Equal(-10001L, payment); // cancellation is not proof of cash coming back

            var reportRows = Convert.ToInt64(database.Scalar(connection,
                "SELECT COUNT(1) FROM provisional_report_lines;") ?? 0L);
            Assert.Equal(0L, reportRows); // a cancelled document is void in reports, not a negative refund
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void FieldGovernanceMigration_BackfillsStableKeysAndKeepsAnswers()
    {
        var folder = Path.Combine(Path.GetTempPath(), "area11-field-migration-test", Guid.NewGuid().ToString("N"));
        var legacyFolder = Path.Combine(folder, "legacy");
        Directory.CreateDirectory(legacyFolder);

        foreach (var source in Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql"))
        {
            if (!Path.GetFileName(source).StartsWith("029_", StringComparison.Ordinal)
                && !Path.GetFileName(source).StartsWith("030_", StringComparison.Ordinal))
            {
                File.Copy(source, Path.Combine(legacyFolder, Path.GetFileName(source)));
            }
        }

        try
        {
            var database = new Database(Path.Combine(folder, "legacy.db"), pooling: false, durable: false);
            var log = new LogService(Path.Combine(folder, "logs"));
            var runner = new MigrationRunner(database, log);
            runner.ApplyPending(legacyFolder);

            database.Tx(connection =>
            {
                database.Execute(connection, @"
INSERT INTO custom_fields(id, entity, label, type, required, active, sort, created_at)
VALUES(7, 'product', 'Legacy shelf', 'text', 0, 1, 1, '2026-01-01');");
                database.Execute(connection, @"
INSERT INTO custom_values(field_id, entity, entity_id, value, updated_at)
VALUES(7, 'product', 42, 'keep this answer', '2026-01-01');");
            });

            // This pre-029 database must receive both the governance and master-foundation migrations.
            Assert.Equal(2, runner.ApplyPending(TestDatabase.MigrationsFolder));
            Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));

            using var connection = database.Open();
            var appliedIds = database.Query<string>(connection,
                "SELECT id FROM _migrations WHERE id LIKE '029_%' OR id LIKE '030_%' ORDER BY id;");
            Assert.Equal(new[] { "029_field_governance", "030_master_foundation" }, appliedIds);
            var row = database.QuerySingle<LegacyFieldRow>(connection, @"
SELECT cf.field_key AS fieldKey, cf.help_text AS helpText, cv.value AS value
FROM custom_fields cf JOIN custom_values cv ON cv.field_id = cf.id
WHERE cf.id = 7;");
            Assert.NotNull(row);
            Assert.Equal("product.custom.7", row!.FieldKey);
            Assert.Equal(string.Empty, row.HelpText);
            Assert.Equal("keep this answer", row.Value);
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }
    }

    private sealed class LegacyFieldRow
    {
        public string? FieldKey { get; set; }

        public string? HelpText { get; set; }

        public string? Value { get; set; }
    }

    private sealed class MigrationMoneyRow
    {
        public long RefundPaisa { get; set; }

        public long CostPaisa { get; set; }
    }

    private sealed class AuditRow
    {
        public string? OldValue { get; set; }

        public string? NewValue { get; set; }
    }
}
