using System.IO;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

/// <summary>
/// Process-local TEST DATA checks. This entry point deliberately never creates App/AppServices:
/// it configures the explicit synthetic folder, opens only its own database and refuses protected
/// writes. The CI step supplies a folder containing only the launcher's two sentinels.
/// </summary>
internal static class TestDataIsolationSmoke
{
    private static int _checks;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("TEST DATA isolation smoke: " + name);
        _checks++;
        Console.WriteLine("PASS TEST DATA isolation: " + name);
    }

    private static string Raw(Database database, string key) => database.Read(connection =>
        database.QuerySingle<string>(connection, "SELECT value FROM settings WHERE key=@key;", new { key })
        ?? "<missing>");

    private static long AuditCount(Database database) => database.Read(connection =>
        Convert.ToInt64(database.Scalar(connection, "SELECT COUNT(1) FROM audit_logs;") ?? 0L));

    public static int Run(string folder)
    {
        var full = Path.GetFullPath(folder);
        TestDataRuntime.Configure(full, seedRequested: false);
        Check(TestDataRuntime.IsActive, "explicit TEST DATA mode is active only in this process");
        Check(string.Equals(AppPaths.DataRoot, full, StringComparison.OrdinalIgnoreCase),
            "application data root is the synthetic folder");
        Check(string.Equals(ShopConfig.DefaultIniPath, Path.Combine(full, "shop.ini"), StringComparison.OrdinalIgnoreCase),
            "shop configuration path is redirected without creating shop.ini");
        Check(!File.Exists(Path.Combine(full, "shop.ini")), "no shop.ini was created");

        var database = new Database(Path.Combine(full, "area11.db"), pooling: false, durable: false);
        var log = new LogService(Path.Combine(full, "logs"));
        new MigrationRunner(database, log).ApplyPending();
        var audit = new AuditService(database, log);
        var permissions = new PermissionService(database, log, audit);
        var settings = new SettingsService(database, audit, log, permissions);
        settings.EnsureDefaults();
        new SeedService(database, log).Seed();
        settings.Reload();
        var owner = database.Read(connection => database.QuerySingle<User>(connection,
            "SELECT id,name,role,active FROM users WHERE role='owner' AND active=1 ORDER BY id LIMIT 1;"))
            ?? throw new InvalidOperationException("TEST DATA isolation smoke: synthetic owner is missing");

        string[] protectedKeys =
        {
            StartupService.ModeKey, FocusGuardService.GuardKey, FocusGuardService.FullscreenKey,
            "session.lastUser", "session.lastStart", "session.lastSeen", "session.cleanExit",
            "session.handoverAt", "session.handoverBy"
        };
        var before = protectedKeys.ToDictionary(key => key, key => Raw(database, key));
        var ordinaryBefore = Raw(database, "store.name");
        var auditsBefore = AuditCount(database);

        Check(!settings.Set(StartupService.ModeKey, StartupService.Auto, owner).Ok,
            "startup setting is refused");
        Check(!settings.Set(FocusGuardService.GuardKey, true, owner).Ok,
            "screen-lock setting is refused");
        Check(!settings.Set(FocusGuardService.FullscreenKey, true, owner).Ok,
            "fullscreen setting is refused");
        Check(!settings.Set("session.lastUser", "Synthetic", owner).Ok,
            "session telemetry through the audited setter is refused");
        Check(!settings.SetUiOnly("session.lastSeen", "Synthetic").Ok,
            "session telemetry through the runtime setter is refused");

        var mixedStartup = settings.SetMany(new Dictionary<string, object?>
        {
            ["store.name"] = "Must not be saved", [StartupService.ModeKey] = StartupService.Auto
        }, owner);
        Check(!mixedStartup.Ok && mixedStartup.NoCommitConfirmed,
            "mixed startup save is refused before any write");
        var mixedTelemetry = settings.SetMany(new Dictionary<string, object?>
        {
            ["store.name"] = "Must not be saved", ["session.handoverAt"] = "Synthetic"
        }, owner);
        Check(!mixedTelemetry.Ok && mixedTelemetry.NoCommitConfirmed,
            "mixed telemetry save is refused before any write");

        var focus = new FocusGuardService(settings, audit, log);
        var status = focus.ReadStatus();
        Check(!status.Enabled && status.Verified, "screen lock is disabled and explicitly verified in TEST DATA");
        var startup = focus.CheckPreviousRunChecked();
        Check(!startup.Ok && startup.NoCommitConfirmed, "startup session telemetry is refused");

        Check(protectedKeys.All(key => Raw(database, key) == before[key]),
            "all protected and session values remain unchanged");
        Check(Raw(database, "store.name") == ordinaryBefore,
            "an ordinary setting in a refused mixed save is not partially written");
        Check(AuditCount(database) == auditsBefore, "refusals do not create settings or focus audits");
        Check(!File.Exists(Path.Combine(full, "shop.ini")), "the refused paths still create no shop.ini");

        Console.WriteLine($"TEST DATA ISOLATION SMOKE: {_checks} PASS, 0 FAIL; database: {full}");
        return 0;
    }
}
