using System.IO;
using System.IO.Compression;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Synthetic isolated DB only. DPAPI/Windows ACL execution remains a separate Windows gate.</summary>
public sealed class EncryptedBackupTests
{
    [Fact]
    public void MissingCredential_ManualAutomaticAndSafetyFailWithoutPlaintext()
    {
        using var fixture = new EncryptedBackupFixture();
        fixture.Store.Value = null;
        Assert.False(fixture.Service.Create(TestData.Owner).Ok);
        Assert.False(fixture.Service.SafetyCopy("test", TestData.Owner).Ok);
        Assert.Null(fixture.Service.RunAutomaticIfDue());
        Assert.NotEmpty(fixture.Service.LastFailure);
        Assert.Empty(Directory.EnumerateFiles(fixture.Backups));
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.Stage));
    }

    [Fact]
    public void CredentialFailure_NeverLogsExceptionOrFallsBack()
    {
        using var fixture = new EncryptedBackupFixture();
        var service = fixture.Build(new ThrowingStore());
        var result = service.Create(TestData.Owner);
        Assert.False(result.Ok);
        Assert.DoesNotContain("SECRET", result.Error ?? string.Empty);
        var logs = Path.Combine(Path.GetDirectoryName(fixture.Test.Database.FilePath)!, "logs");
        foreach (var log in Directory.EnumerateFiles(logs)) Assert.DoesNotContain("SECRET", File.ReadAllText(log));
        Assert.Empty(Directory.EnumerateFiles(fixture.Backups));
    }

    [Fact]
    public void PasswordSetup_RequiresMatchingConfirmationAndCurrentOwner()
    {
        using var fixture = new EncryptedBackupFixture();
        fixture.Store.Value = null;
        Assert.False(fixture.Service.ConfigurePassword(TestData.Cashier(fixture.Test),
            TestBackupPasswordStore.Password, TestBackupPasswordStore.Password).Ok);
        Assert.False(fixture.Service.ConfigurePassword(TestData.Owner, TestBackupPasswordStore.Password, "different").Ok);
        Assert.False(fixture.Service.ConfigurePassword(TestData.Owner, "short", "short").Ok);
        Assert.Null(fixture.Store.Value);
        Assert.True(fixture.Service.ConfigurePassword(TestData.Owner,
            TestBackupPasswordStore.Password, TestBackupPasswordStore.Password).Ok);
        Assert.True(fixture.Service.PasswordConfigured);
        fixture.Test.Database.Tx(connection => fixture.Test.Database.Execute(connection, "UPDATE users SET active = 0 WHERE id = 1;"));
        Assert.False(fixture.Service.ConfigurePassword(TestData.Owner,
            "replacement-test-password", "replacement-test-password").Ok);
        Assert.Equal(TestBackupPasswordStore.Password, fixture.Store.Value);
    }

    [Fact]
    public void AutomaticFlag_DoesNotBypassPublicActorCheck()
    {
        using var fixture = new EncryptedBackupFixture();
        Assert.False(fixture.Service.Create(null, automatic: true).Ok);
        Assert.False(fixture.Service.Create(TestData.Cashier(fixture.Test), automatic: true).Ok);
        Assert.Empty(Directory.EnumerateFiles(fixture.Backups));
    }

    [Fact]
    public void Rotation_OldFileNeedsOriginalPassword_NewSafetyUsesLocalPassword()
    {
        using var fixture = new EncryptedBackupFixture();
        TestData.AddProduct(fixture.Test, name: "In old package");
        var made = fixture.Service.Create(TestData.Owner);
        Assert.True(made.Ok, made.Error);
        const string replacement = "replacement-synthetic-local-password";
        Assert.True(fixture.Service.ConfigurePassword(TestData.Owner, replacement, replacement).Ok);
        TestData.AddProduct(fixture.Test, name: "Current shop");
        Assert.False(fixture.Service.Restore(made.Value!.FullPath, TestData.Owner).Ok);
        Assert.Equal(2L, fixture.CountProducts());
        var restored = fixture.Service.Restore(made.Value.FullPath, TestData.Owner, TestBackupPasswordStore.Password);
        Assert.True(restored.Ok, restored.Error);
        Assert.Equal(1L, fixture.CountProducts());
        var safety = Path.Combine(fixture.Backups, restored.Value!.SafetyCopy);
        using var output = new MemoryStream();
        using var input = File.OpenRead(safety);
        BackupPackage.Decrypt(input, output, replacement);
        Assert.NotEqual(0, output.Length);
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.Stage));
    }

    [Fact]
    public void OriginalPasswordOnNewCredentialStore_RestoresWithoutOriginalWindowsProfile()
    {
        using var fixture = new EncryptedBackupFixture();
        TestData.AddProduct(fixture.Test, name: "Original package");
        var made = fixture.Service.Create(TestData.Owner);
        Assert.True(made.Ok, made.Error);
        TestData.AddProduct(fixture.Test, name: "New machine state");
        var otherStore = new TestBackupPasswordStore { Value = "new-machine-synthetic-password" };
        var otherService = fixture.Build(otherStore);
        var restored = otherService.Restore(made.Value!.FullPath, TestData.Owner, TestBackupPasswordStore.Password);
        Assert.True(restored.Ok, restored.Error);
        Assert.Equal(1L, fixture.CountProducts());
        // This simulates credential independence, NOT a genuine new-PC/DPAPI test.
    }

    [Fact]
    public void EncryptedRestore_PreservesPartnerContactsAndPlaceExternalIds()
    {
        using var fixture = new EncryptedBackupFixture();
        var customerId = TestData.AddCustomer(fixture.Test, name: "Backed-up Customer");
        var supplierId = TestData.AddSupplier(fixture.Test, name: "Backed-up Supplier");
        var area = new PlaceService(fixture.Test.Database, fixture.Test.Audit, fixture.Test.Log)
            .Ensure(TestData.Owner, PlaceKind.Customer, "Satellite Town").Value!;
        var city = new PlaceService(fixture.Test.Database, fixture.Test.Audit, fixture.Test.Log)
            .Ensure(TestData.Owner, PlaceKind.Supplier, "Lahore").Value!;
        fixture.Test.Database.Tx(connection =>
        {
            fixture.Test.Database.Execute(connection, @"
UPDATE customers SET phone2 = '0321-7654321', address = 'House 10, Street 2', place_id = @placeId WHERE id = @id;",
                new { id = customerId, placeId = area.Id });
            fixture.Test.Database.Execute(connection, @"
UPDATE suppliers SET address = 'Warehouse 6, Lahore', place_id = @placeId WHERE id = @id;",
                new { id = supplierId, placeId = city.Id });
        });

        var made = fixture.Service.Create(TestData.Owner);
        Assert.True(made.Ok, made.Error);
        fixture.Test.Database.Tx(connection =>
        {
            fixture.Test.Database.Execute(connection, @"
UPDATE customers SET phone2 = 'changed after backup', address = 'changed after backup' WHERE id = @id;",
                new { id = customerId });
            fixture.Test.Database.Execute(connection,
                "UPDATE places SET external_id = 'changed-area-id' WHERE id = @id;", new { id = area.Id });
        });

        var restored = fixture.Service.Restore(made.Value!.FullPath, TestData.Owner);
        Assert.True(restored.Ok, restored.Error);

        using var connection = fixture.Test.Database.Open();
        Assert.Equal("0321-7654321", fixture.Test.Database.Scalar(connection,
            "SELECT phone2 FROM customers WHERE id = @id;", new { id = customerId })?.ToString());
        Assert.Equal("House 10, Street 2", fixture.Test.Database.Scalar(connection,
            "SELECT address FROM customers WHERE id = @id;", new { id = customerId })?.ToString());
        Assert.Equal("Warehouse 6, Lahore", fixture.Test.Database.Scalar(connection,
            "SELECT address FROM suppliers WHERE id = @id;", new { id = supplierId })?.ToString());
        Assert.Equal(area.ExternalId, fixture.Test.Database.Scalar(connection,
            "SELECT external_id FROM places WHERE id = @id;", new { id = area.Id })?.ToString());
        Assert.Equal(city.ExternalId, fixture.Test.Database.Scalar(connection,
            "SELECT external_id FROM places WHERE id = @id;", new { id = city.Id })?.ToString());
        Assert.Equal(area.Id, Convert.ToInt32(fixture.Test.Database.Scalar(connection,
            "SELECT place_id FROM customers WHERE id = @id;", new { id = customerId })));
        Assert.Equal(city.Id, Convert.ToInt32(fixture.Test.Database.Scalar(connection,
            "SELECT place_id FROM suppliers WHERE id = @id;", new { id = supplierId })));
    }

    [Fact]
    public void EncryptedA11Bak_WithPre059Database_RestoresAndReceivesPendingMigration()
    {
        using var fixture = new EncryptedBackupFixture();
        var oldRoot = Path.Combine(fixture.Root, "before-059");
        var migrationsFolder = Path.Combine(oldRoot, "migrations");
        Directory.CreateDirectory(migrationsFolder);
        var migrations = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
            .OrderBy(path => Path.GetFileName(path) ?? string.Empty, StringComparer.Ordinal).ToArray();
        var before059 = migrations.Where(path => string.CompareOrdinal(
            Path.GetFileName(path), "059_partner_contacts_and_place_external_id.sql") < 0).ToArray();
        foreach (var source in before059)
            File.Copy(source, Path.Combine(migrationsFolder, Path.GetFileName(source) ?? string.Empty));

        var legacyDatabasePath = Path.Combine(oldRoot, "area11.db");
        var legacyDatabase = new Database(legacyDatabasePath, pooling: false, durable: false);
        var legacyLog = new LogService(Path.Combine(oldRoot, "logs"));
        var legacyRunner = new MigrationRunner(legacyDatabase, legacyLog);
        Assert.Equal(before059.Length, legacyRunner.ApplyPending(migrationsFolder));
        var legacyPlaceCount = legacyDatabase.Tx(connection =>
        {
            legacyDatabase.Execute(connection, @"
INSERT INTO places(id, name, type, active, created_at)
VALUES(31, 'Legacy Area', 'customer', 1, '2026-01-01 09:00:00'),
      (32, 'Legacy City', 'supplier', 1, '2026-01-01 09:00:00');");
            legacyDatabase.Execute(connection, @"
INSERT INTO customers(id, name, phone, category, notes, active, created_at, place_id)
VALUES(401, 'Legacy Customer', '0300-5550011', 'normal', 'keep this note', 1, '2026-01-01', 31);");
            legacyDatabase.Execute(connection, @"
INSERT INTO suppliers(id, name, phone, address, active, created_at, place_id)
VALUES(402, 'Legacy Supplier', '042-5550011', 'Old supplier street', 1, '2026-01-01', 32);");
            return Convert.ToInt32(legacyDatabase.Scalar(connection, "SELECT COUNT(1) FROM places;") ?? 0L);
        });

        var legacyZip = Path.Combine(oldRoot, "legacy.zip");
        using (var file = File.Create(legacyZip))
        using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
        {
            var databaseEntry = archive.CreateEntry("area11.db", CompressionLevel.Optimal);
            using (var output = databaseEntry.Open())
            using (var input = File.OpenRead(legacyDatabasePath))
                input.CopyTo(output);
            var manifest = archive.CreateEntry("area11-backup.txt", CompressionLevel.NoCompression);
            using var writer = new StreamWriter(manifest.Open());
            writer.WriteLine("area11-backup");
            writer.WriteLine("version=pre-059 synthetic fixture");
            writer.WriteLine("photos=0");
        }

        var legacyPackage = Path.Combine(oldRoot, "legacy-before-059.a11bak");
        using (var packageInput = File.OpenRead(legacyZip))
        using (var packageOutput = File.Create(legacyPackage))
            BackupPackage.Encrypt(packageInput, packageOutput, TestBackupPasswordStore.Password);

        var restored = fixture.Service.Restore(legacyPackage, TestData.Owner);
        Assert.True(restored.Ok, restored.Error);
        Assert.Equal(migrations.Length - before059.Length,
            new MigrationRunner(fixture.Test.Database, fixture.Test.Log)
                .ApplyPending(TestDatabase.MigrationsFolder));

        using var connection = fixture.Test.Database.Open();
        Assert.Equal("0300-5550011", fixture.Test.Database.Scalar(connection,
            "SELECT phone FROM customers WHERE id = 401;")?.ToString());
        Assert.Equal("keep this note", fixture.Test.Database.Scalar(connection,
            "SELECT notes FROM customers WHERE id = 401;")?.ToString());
        Assert.Null(fixture.Test.Database.Scalar(connection, "SELECT phone2 FROM customers WHERE id = 401;"));
        Assert.Null(fixture.Test.Database.Scalar(connection, "SELECT address FROM customers WHERE id = 401;"));
        Assert.Equal("Old supplier street", fixture.Test.Database.Scalar(connection,
            "SELECT address FROM suppliers WHERE id = 402;")?.ToString());
        Assert.Equal(31, Convert.ToInt32(fixture.Test.Database.Scalar(connection,
            "SELECT place_id FROM customers WHERE id = 401;")));
        Assert.Equal(32, Convert.ToInt32(fixture.Test.Database.Scalar(connection,
            "SELECT place_id FROM suppliers WHERE id = 402;")));
        var externalIds = fixture.Test.Database.Query<string>(connection,
            "SELECT external_id FROM places ORDER BY id;");
        Assert.Equal(legacyPlaceCount, externalIds.Count);
        Assert.Equal(legacyPlaceCount, externalIds.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(externalIds, externalId => Assert.True(
            externalId.Length is 32 or 36
            && externalId.All(character => char.IsAsciiHexDigit(character) || character == '-')));
        Assert.All(fixture.Test.Database.Query<string>(connection,
            "SELECT external_id FROM places WHERE id IN (31, 32) ORDER BY id;"),
            externalId => Assert.Matches("^[0-9a-f]{32}$", externalId));
    }

    [Fact]
    public void Legacy_RequiresExplicitAcceptanceAndCurrentOwner()
    {
        using var fixture = new EncryptedBackupFixture();
        TestData.AddProduct(fixture.Test);
        var made = fixture.Service.Create(TestData.Owner);
        Assert.True(made.Ok, made.Error);
        var legacy = Path.Combine(fixture.Root, "old.db");
        using (var zip = TestBackupPasswordStore.OpenArchive(made.Value!.FullPath))
            zip.GetEntry("area11.db")!.ExtractToFile(legacy);
        Assert.False(fixture.Service.Restore(legacy, TestData.Owner).Ok);
        Assert.False(fixture.Service.RestoreLegacy(legacy, TestData.Owner, false).Ok);
        Assert.False(fixture.Service.RestoreLegacy(legacy, TestData.Cashier(fixture.Test), true).Ok);
        fixture.Test.Database.Tx(connection => fixture.Test.Database.Execute(connection, "UPDATE users SET active = 0 WHERE id = 1;"));
        Assert.False(fixture.Service.RestoreLegacy(legacy, TestData.Owner, true).Ok);
        Assert.Equal(1L, fixture.CountProducts());
    }

    [Theory]
    [InlineData("photos/../escape.jpg")]
    [InlineData("photos/CON.jpg")]
    [InlineData("photos/C:/escape.jpg")]
    [InlineData("photos/a\\..\\escape.jpg")]
    [InlineData("photos/trailing. /a.jpg")]
    [InlineData("area11.db")]
    [InlineData("unexpected.bin")]
    public void AuthenticatedButUnsafeArchive_IsRejectedBeforeSafetyOrLiveChanges(string name)
    {
        using var fixture = new EncryptedBackupFixture();
        TestData.AddProduct(fixture.Test, name: "First");
        var made = fixture.Service.Create(TestData.Owner);
        Assert.True(made.Ok, made.Error);
        TestData.AddProduct(fixture.Test, name: "Still here");
        TestBackupPasswordStore.RewriteArchive(made.Value!.FullPath, zip =>
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write("bad entry");
        });
        Assert.False(fixture.Service.Restore(made.Value.FullPath, TestData.Owner).Ok);
        Assert.Equal(2L, fixture.CountProducts());
        Assert.DoesNotContain(fixture.Service.List(), file => file.IsSafetyCopy);
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.Stage));
    }

    [Fact]
    public void FailedDestination_DoesNotDeleteExistingFile_AndCleansStaging()
    {
        using var fixture = new EncryptedBackupFixture();
        var path = Path.Combine(fixture.Backups, "existing.a11bak");
        File.WriteAllText(path, "keep older backup");
        fixture.Store.Value = null;
        Assert.False(fixture.Service.Create(TestData.Owner, destinationFile: path).Ok);
        Assert.Equal("keep older backup", File.ReadAllText(path));
        Assert.Single(Directory.EnumerateFiles(fixture.Backups));
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.Stage));
    }

    [Fact]
    public void Retention_PreservesLegacyAutomaticAndForeignFiles()
    {
        using var fixture = new EncryptedBackupFixture();
        var legacy = Path.Combine(fixture.Backups, "area11-backup-20200101-000000-000-auto.zip");
        var foreign = Path.Combine(fixture.Backups, "other.a11bak");
        File.WriteAllText(legacy, "legacy evidence");
        File.WriteAllText(foreign, "foreign evidence");
        Assert.True(fixture.Test.Settings.Set("backup.keep", 1, TestData.Owner).Ok);
        Assert.True(fixture.Service.Create(TestData.Owner, automatic: true).Ok);
        var newest = fixture.Service.Create(TestData.Owner, automatic: true);
        Assert.True(newest.Ok, newest.Error);
        Assert.True(File.Exists(newest.Value!.FullPath));
        Assert.Equal("legacy evidence", File.ReadAllText(legacy));
        Assert.Equal("foreign evidence", File.ReadAllText(foreign));
        Assert.Single(fixture.Service.List(), file => file.IsAutomatic && file.IsEncrypted);
        Assert.Contains(fixture.Service.List(), file => !file.IsEncrypted && file.ProtectionLabel.Contains("unverified"));
    }

    [Fact]
    public void Password_IsAbsentFromSettingsAuditAndPackagePlaintext()
    {
        using var fixture = new EncryptedBackupFixture();
        Assert.True(fixture.Service.ConfigurePassword(TestData.Owner,
            TestBackupPasswordStore.Password, TestBackupPasswordStore.Password).Ok);
        var made = fixture.Service.Create(TestData.Owner);
        Assert.True(made.Ok, made.Error);
        var persisted = fixture.Test.Database.Tx(connection =>
            string.Join(" ", fixture.Test.Database.Query<string>(connection, "SELECT value FROM settings;"))
            + string.Join(" ", fixture.Test.Database.Query<string>(connection, "SELECT COALESCE(details,'') FROM audit_logs;")));
        Assert.DoesNotContain(TestBackupPasswordStore.Password, persisted);
        Assert.DoesNotContain(TestBackupPasswordStore.Password, System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(made.Value!.FullPath)));
    }

    [Fact]
    public void ValidPackage_StillRequiresLocalSafetyPasswordBeforeRestore()
    {
        using var fixture = new EncryptedBackupFixture();
        TestData.AddProduct(fixture.Test);
        var made = fixture.Service.Create(TestData.Owner);
        Assert.True(made.Ok, made.Error);
        TestData.AddProduct(fixture.Test, name: "Still live");
        fixture.Store.Value = null;
        Assert.False(fixture.Service.Restore(made.Value!.FullPath, TestData.Owner, TestBackupPasswordStore.Password).Ok);
        Assert.Equal(2L, fixture.CountProducts());
        Assert.DoesNotContain(fixture.Service.List(), file => file.IsSafetyCopy);
    }

    [Fact]
    public void ExplicitOwnerLegacyZip_StillValidatesDatabaseAndMakesEncryptedSafety()
    {
        using var fixture = new EncryptedBackupFixture();
        TestData.AddProduct(fixture.Test);
        var made = fixture.Service.Create(TestData.Owner);
        Assert.True(made.Ok, made.Error);
        var legacy = Path.Combine(fixture.Root, "legacy.zip");
        using (var input = File.OpenRead(made.Value!.FullPath))
        using (var output = File.Create(legacy))
            BackupPackage.Decrypt(input, output, TestBackupPasswordStore.Password);
        TestData.AddProduct(fixture.Test, name: "Current data");
        var restored = fixture.Service.RestoreLegacy(legacy, TestData.Owner, true);
        Assert.True(restored.Ok, restored.Error);
        Assert.Equal(1L, fixture.CountProducts());
        var safety = Assert.Single(fixture.Service.List(), file => file.IsSafetyCopy);
        Assert.True(safety.IsEncrypted);
        Assert.True(File.Exists(legacy));
    }

    [Fact]
    public void OversizedManifest_IsRejectedBeforeLiveReplacement()
    {
        using var fixture = new EncryptedBackupFixture();
        var made = fixture.Service.Create(TestData.Owner);
        Assert.True(made.Ok, made.Error);
        TestBackupPasswordStore.RewriteArchive(made.Value!.FullPath, zip =>
        {
            zip.GetEntry("area11-backup.txt")!.Delete();
            using var output = zip.CreateEntry("area11-backup.txt").Open();
            output.Write(new byte[65537]);
        });
        Assert.False(fixture.Service.Restore(made.Value.FullPath, TestData.Owner).Ok);
        Assert.DoesNotContain(fixture.Service.List(), file => file.IsSafetyCopy);
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.Stage));
    }

    [Fact]
    public void ExcessiveDirectoryCount_IsRejectedBeforeZipEntryAllocation()
    {
        using var fixture = new EncryptedBackupFixture();
        var made = fixture.Service.Create(TestData.Owner);
        Assert.True(made.Ok, made.Error);
        using var plain = new MemoryStream();
        using (var input = File.OpenRead(made.Value!.FullPath))
            BackupPackage.Decrypt(input, plain, TestBackupPasswordStore.Password);
        var payload = plain.ToArray();
        // Our writer emits a comment-free EOCD. Forge both count fields; keep valid encryption.
        payload[^14] = 0xff; payload[^13] = 0xff;
        payload[^12] = 0xff; payload[^11] = 0xff;
        using (var output = File.Create(made.Value.FullPath))
            BackupPackage.Encrypt(new MemoryStream(payload), output, TestBackupPasswordStore.Password);
        Assert.False(fixture.Service.Restore(made.Value.FullPath, TestData.Owner).Ok);
        Assert.DoesNotContain(fixture.Service.List(), file => file.IsSafetyCopy);
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.Stage));
    }

    private sealed class ThrowingStore : IBackupPasswordStore
    {
        public string? Load() => throw new InvalidOperationException("SECRET must never reach UI/log");
        public void Save(string password) => throw new InvalidOperationException("SECRET");
    }

    private sealed class EncryptedBackupFixture : IDisposable
    {
        public TestDatabase Test { get; } = new();
        public TestBackupPasswordStore Store { get; } = new();
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "area11-encrypted-backup-tests", Guid.NewGuid().ToString("N"));
        public string Backups => Path.Combine(Root, "backups");
        public string Stage => Path.Combine(Root, "stage");
        public BackupService Service { get; }
        public EncryptedBackupFixture()
        {
            Directory.CreateDirectory(Stage);
            Service = Build(Store);
        }
        public BackupService Build(IBackupPasswordStore store) => new(Test.Database, Test.Settings, Test.Audit,
            new PermissionService(Test.Database, Test.Log, Test.Audit), Test.Log,
            Path.Combine(Root, "photos"), Backups, store, Stage);
        public long CountProducts() => Test.Database.Tx(connection => Convert.ToInt64(
            Test.Database.Scalar(connection, "SELECT COUNT(*) FROM products;") ?? 0L));
        public void Dispose()
        {
            Test.Dispose();
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
    }
}
