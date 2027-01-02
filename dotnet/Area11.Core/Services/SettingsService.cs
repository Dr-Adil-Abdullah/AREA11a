using System.Globalization;
using System.Text.Json;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// The shop's settings: business rules, printing, receipt text, menu preferences and the catalog
/// of application section labels. A key that is not in <see cref="Defaults"/> cannot be written -
/// a typo becomes an error, not a
/// silent second setting.
/// Values are stored as JSON so a string stays a string, a number stays a number and a
/// list stays a list (Spec 6.1). Every change is audited with old → new.
/// </summary>
public sealed class SettingsService
{
    private static readonly IReadOnlyDictionary<string, string> Defaults = BuildDefaults();

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly LogService _log;
    private readonly PermissionService? _permissions;
    private readonly Dictionary<string, string> _cache = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public SettingsService(Database db, AuditService audit, LogService log, PermissionService? permissions = null)
    {
        _db = db;
        _audit = audit;
        _log = log;
        _permissions = permissions;
        Reload();
    }

    // Narrow composition/cache bridge for FocusGuardService's atomic shared telemetry transaction.
    internal Database SessionTelemetryDatabase => _db;

    internal void PublishSessionTelemetry(IReadOnlyDictionary<string, string> values)
    {
        lock (_gate)
        {
            foreach (var pair in values)
            {
                if (pair.Key is not ("session.lastUser" or "session.lastStart" or "session.lastSeen" or "session.cleanExit"))
                    throw new InvalidOperationException("Not a session telemetry key.");
                _cache[pair.Key] = pair.Value;
            }
        }
    }

    public static IReadOnlyCollection<string> KnownKeys => Defaults.Keys.ToArray();

    /// <summary>Writes any key that is missing in the database (first start or after an update).</summary>
    public int EnsureDefaults()
    {
        var inserted = 0;

        _db.Tx(connection =>
        {
            foreach (var pair in Defaults)
            {
                var exists = Convert.ToInt64(
                    _db.Scalar(connection, "SELECT COUNT(1) FROM settings WHERE key = @key;", new { key = pair.Key }) ?? 0L);

                if (exists > 0)
                {
                    continue;
                }

                _db.Execute(connection,
                    "INSERT INTO settings(key, value, updated_at) VALUES(@key, @value, @at);",
                    new { key = pair.Key, value = pair.Value, at = Clock.Now() });

                inserted++;
            }
        });

        Reload();
        return inserted;
    }

    public void Reload()
    {
        var rows = new List<SettingRow>();

        try
        {
            using var connection = _db.Open();
            rows = _db.Query<SettingRow>(connection, "SELECT key, value, updated_at FROM settings;");
        }
        catch (SqliteException exception)
        {
            // The very first start runs before the migration; defaults are enough until then.
            _log.Warn($"Settings could not be read yet ({exception.Message}); using defaults.");
        }

        lock (_gate)
        {
            _cache.Clear();

            foreach (var pair in Defaults)
            {
                _cache[pair.Key] = pair.Value;
            }

            foreach (var row in rows)
            {
                if (Defaults.ContainsKey(row.Key))
                {
                    _cache[row.Key] = row.Value;
                }
            }
        }
    }

    /// <summary>Security projection reads the CURRENT DB/main switch,not this instance's UI cache.
    /// Within Snapshot/Tx this borrows that same connection. Missing keeps the shipped ON default;
    /// malformed/read failure denies visibility. It does not overwrite unsaved Settings UI text.</summary>
    public bool CurrentFinancialVisibility()
    {
        try
        {
            return _db.Read(connection =>
            {
                var raw = _db.QuerySingle<string>(connection,
                    "SELECT value FROM settings WHERE key=@key;", new { key = MasterFoundationSettings.ProfitShowMargins });
                return raw is null || (bool.TryParse(raw, out var flag) ? flag
                    : long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number != 0);
            });
        }
        catch (Exception exception)
        {
            _log.Error("Financial visibility could not be verified.", exception);
            return false;
        }
    }

    /// <summary>Current persisted screen-lock switch, not the UI cache. Only JSON booleans and
    /// legacy 0/1 are evidence. Missing/malformed/unreadable is unknown, never a fabricated OFF.
    /// Read-only: does not refresh an open edit baseline, repair data, or change financial policy.</summary>
    public ServiceResult<bool> ReadCurrentFocusGuard()
    {
        try
        {
            return _db.Read(connection =>
            {
                var raw = _db.QuerySingle<string>(connection,
                    "SELECT value FROM settings WHERE key=@key;", new { key = FocusGuardService.GuardKey });
                return raw?.Trim() switch
                {
                    "true" or "1" => ServiceResult<bool>.Success(true),
                    "false" or "0" => ServiceResult<bool>.Success(false),
                    _ => ServiceResult<bool>.Fail("The screen-lock setting is missing or invalid.")
                };
            });
        }
        catch (Exception)
        {
            // The runtime guard logs a transition once, never a credential-bearing raw exception.
            return ServiceResult<bool>.Fail("The screen-lock setting could not be read.");
        }
    }

    /// <summary>Current persisted startup mode, not the UI cache. Missing/malformed/unreadable
    /// is unknown. D-119/C runtime fallback belongs to StartupService, never a database repair.</summary>
    public ServiceResult<string> ReadCurrentStartupMode()
    {
        try
        {
            return _db.Read(connection =>
            {
                var raw = _db.QuerySingle<string>(connection,
                    "SELECT value FROM settings WHERE key=@key;", new { key = StartupService.ModeKey });
                var mode = JsonSerializer.Deserialize<string>(raw ?? "null");
                return mode is StartupService.Manual or StartupService.Auto or StartupService.Protected
                    ? ServiceResult<string>.Success(mode)
                    : ServiceResult<string>.Fail("The startup mode is missing or invalid.");
            });
        }
        catch (Exception)
        {
            return ServiceResult<string>.Fail("The startup mode could not be read.");
        }
    }

    public string GetRaw(string key)
    {
        lock (_gate)
        {
            return _cache.TryGetValue(key, out var value) ? value : "null";
        }
    }

    public string GetString(string key)
    {
        var raw = GetRaw(key);

        try
        {
            return JsonSerializer.Deserialize<string>(raw) ?? string.Empty;
        }
        catch (JsonException)
        {
            return raw.Trim('"');
        }
    }

    public long GetLong(string key, long fallback = 0) =>
        long.TryParse(GetRaw(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;

    public int GetInt(string key, int fallback = 0) =>
        int.TryParse(GetRaw(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;

    public double GetDouble(string key, double fallback = 0) =>
        double.TryParse(GetRaw(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;

    /// <summary>
    /// The owner's three expiry bands, read fresh from `expiry.levels` (F-29). A broken value is
    /// repaired by <see cref="ExpiryLevels.Read"/> instead of crashing a screen.
    /// </summary>
    public ExpiryLevels ExpiryBands => ExpiryLevels.Read(GetRaw("expiry.levels"));

    public bool GetBool(string key, bool fallback = false)
    {
        var raw = GetRaw(key);
        if (bool.TryParse(raw, out var value))
        {
            return value;
        }

        return GetLong(key, fallback ? 1 : 0) != 0;
    }

    public List<T> GetList<T>(string key)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(GetRaw(key), Json.ReadOptions) ?? new List<T>();
        }
        catch (JsonException exception)
        {
            _log.Error($"Setting '{key}' is not a valid list.", exception);
            return new List<T>();
        }
    }

    /// <summary>
    /// A **silent value** (the session heartbeat, a last-seen stamp) is stored like any other setting,
    /// but it is deliberately **not** written into the black box: it changes nothing about money or
    /// stock, and a stamp written every 30 seconds would push the real changes off the page.
    ///
    /// The key must still exist in <see cref="Defaults"/> - an unknown key is a bug in the caller,
    /// not a preference, and is refused rather than written.
    /// </summary>
    public ServiceResult SetUiOnly(string key, object? value)
    {
        if (TestDataRuntime.IsActive && key.StartsWith("session.", StringComparison.Ordinal))
            return new ServiceResult
            {
                Error = "TEST DATA mode does not write session telemetry.",
                NoCommitConfirmed = true
            };
        if (!Defaults.ContainsKey(key))
        {
            return ServiceResult.Fail($"Unknown setting '{key}'.");
        }

        // Actorless writes are runtime bookkeeping, never arbitrary shop/security/cloud configuration.
        if (!IsRuntimePreference(key))
            return ServiceResult.Fail("This setting must use the authorized, audited settings path.");

        if (key == AuthService.RecoveryWordKey)
            return ServiceResult.Fail("The recovery word must use the owner-only secret settings path.");
        if (key == FocusGuardService.GuardKey)
            return ServiceResult.Fail("Screen lock must use the audited owner settings path.");
        if (key == FocusGuardService.FullscreenKey)
            return ServiceResult.Fail("Full screen must use the audited owner settings path.");
        if (key == MasterFoundationSettings.ProfitShowMargins)
            return ServiceResult.Fail("Financial visibility must use the audited owner settings path.");
        if (key is "discount.billBasis" or "discount.blockBelowCost")
            return ServiceResult.Fail("Pricing policy must use the audited owner settings path.");

        // Application words are owner-visible settings, not transient UI preferences. Keep them on
        // the validated, permission-checked and audited SetMany/AppLabelService path.
        if (key.StartsWith("labels.", StringComparison.Ordinal))
        {
            return ServiceResult.Fail("Application labels must be saved through the audited settings path.");
        }
        if (key.StartsWith("appearance.", StringComparison.Ordinal))
        {
            return ServiceResult.Fail("Application appearance must be saved through the audited settings path.");
        }
        if (string.Equals(key, "brand.appName", StringComparison.Ordinal))
        {
            return ServiceResult.Fail("The application name must be saved through the audited settings path.");
        }

        try
        {
            var json = JsonSerializer.Serialize(value);

            // A block-bodied lambda on purpose: it can only mean "no result", so the call cannot be
            // read either way by the compiler or by the next reader.
            _db.Tx(connection =>
            {
                _db.Execute(connection, @"
INSERT INTO settings(key, value, updated_at) VALUES(@key, @value, @at)
ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_at = excluded.updated_at;",
                    new { key, value = json, at = Clock.Now() });
            });

            lock (_gate)
            {
                _cache[key] = json;
            }

            return ServiceResult.Success();
        }
        catch (Exception exception)
        {
            _log.Error($"The preference '{key}' could not be saved.", exception);
            return ServiceResult.Fail("The preference could not be saved.");
        }
    }

    private static bool IsSessionTelemetryKey(string key) => key is
        "session.lastUser" or "session.lastStart" or "session.lastSeen" or "session.cleanExit"
        or "session.handoverAt" or "session.handoverBy";

    private static bool IsRuntimePreference(string key) => key is
        "session.lastUser" or "session.lastStart" or "session.lastSeen" or "session.cleanExit"
        or "session.handoverAt" or "session.handoverBy"
        or "backup.lastRunAt" or "backup.lastFile" or "backup.lastRestoreSummary"
        or "sync.lastSyncAt" or "sync.status" or "sync.lastError"
        or "hardware.testedAt" or "hardware.testedBy" or "hardware.note" or "hardware.testedWidth" or "hardware.passed";

    /// <summary>Fixed local installer/emergency-start paths only, not a general actorless setter.
    /// Windows registry/CLI trust is separate from in-app session authorization.</summary>
    internal ServiceResult SaveSystemStartupMode(bool automatic)
    {
        if (TestDataRuntime.IsActive)
            return new ServiceResult
            {
                Error = "TEST DATA mode never changes Windows startup settings.",
                NoCommitConfirmed = true
            };
        var json = JsonSerializer.Serialize(automatic ? StartupService.Auto : StartupService.Manual);
        try
        {
            _db.Tx(connection =>
            {
                var old = _db.Scalar(connection, "SELECT value FROM settings WHERE key = @key;", new { key = StartupService.ModeKey })?.ToString();
                _db.Execute(connection, @"
INSERT INTO settings(key, value, updated_at) VALUES(@key, @value, @at)
ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_at = excluded.updated_at;",
                    new { key = StartupService.ModeKey, value = json, at = Clock.Now() });
                if (automatic)
                    _audit.Record(connection, null, "Settings", "settings_change", "settings", StartupService.ModeKey, old, json);
            });
            lock (_gate) { _cache[StartupService.ModeKey] = json; }
            return ServiceResult.Success();
        }
        catch (Exception exception)
        {
            _log.Error("The system startup mode could not be saved.", exception);
            return ServiceResult.Fail("The startup mode could not be saved.");
        }
    }

    /// <summary>Fixed Shift-at-startup recovery only: manual mode AND its system audit in one
    /// observed transaction. No actorless arbitrary key/value, no Focus Guard or installer write.</summary>
    internal ServiceResult ResetStartupForRecovery()
    {
        if (TestDataRuntime.IsActive)
            return new ServiceResult
            {
                Error = "TEST DATA mode never changes Windows startup settings.",
                NoCommitConfirmed = true
            };
        var outcome = new TransactionOutcome();
        var committed = false;
        var json = JsonSerializer.Serialize(StartupService.Manual);
        try
        {
            var receipt = _db.Tx(connection =>
            {
                var old = _db.Scalar(connection, "SELECT value FROM settings WHERE key=@key;",
                    new { key = StartupService.ModeKey })?.ToString();
                _db.Execute(connection, @"
INSERT INTO settings(key,value,updated_at) VALUES(@key,@value,@at)
ON CONFLICT(key) DO UPDATE SET value=excluded.value,updated_at=excluded.updated_at;",
                    new { key = StartupService.ModeKey, value = json, at = Clock.Now() });
                _audit.Record(connection, null, "Auth", "protection_reset", "settings", StartupService.ModeKey,
                    old, json, "Startup mode reset to manual by Shift-at-startup recovery; Windows cleanup is a separate best-effort stage. Screen lock is unchanged.");
                return new SettingsEditForm(_db, new Dictionary<string, string> { [StartupService.ModeKey] = json },
                    new Dictionary<string, string> { [StartupService.ModeKey] = SettingFingerprint(connection, StartupService.ModeKey) }, false);
            }, outcome);
            committed = true;
            lock (_gate) _cache[StartupService.ModeKey] = json;
            return new ServiceResult { Ok = true, SettingsEdit = receipt };
        }
        catch (Exception exception)
        {
            _log.Error("Startup recovery save did not finish. Exception type: " + exception.GetType().Name);
            return new ServiceResult { NoCommitConfirmed = !committed && outcome.NoCommitConfirmed,
                Error = committed ? "SAVED. Manual startup and its audit were stored, but local refresh failed. Verify before retrying."
                    : outcome.NoCommitConfirmed ? "Startup recovery was not saved; no commit was made."
                    : "Startup recovery saving is unconfirmed. Verify startup settings and the black box before retrying." };
        }
    }

    /// <summary>Verification only, never a rebase: do not clean Windows entries for a newer mode.</summary>
    internal bool MatchesStartupRecovery(SettingsEditForm receipt)
    {
        try
        {
            // RequireEdit needs an owning write transaction. Read/Snapshot cannot satisfy that guard.
            // This transaction only checks the original receipt; it ends BEFORE Windows cleanup.
            return _db.Tx(connection =>
            {
                RequireEdit(connection, receipt, new[] { StartupService.ModeKey });
                return receipt.GetRaw(StartupService.ModeKey) == JsonSerializer.Serialize(StartupService.Manual);
            });
        }
        catch (Exception) { return false; }
    }

    /// <summary>Current local Settings reader; this is not proof of an authenticated session.</summary>
    public ServiceResult CheckAccess(User? actor)
    {
        try
        {
            _db.Read(connection => RequireWriter(connection, actor, new[] { "store.name" }));
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Settings access could not be checked.", exception);
            return ServiceResult.Fail("Settings access could not be checked. Refresh and try again.");
        }
    }

    public ServiceResult CheckCloudAccess(User? actor)
    {
        try
        {
            _db.Read(connection => RequireWriter(connection, actor, new[] { SyncService.KeyKey }));
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Cloud settings access could not be checked.", exception);
            return ServiceResult.Fail("Cloud settings access could not be checked.");
        }
    }

    private User RequireWriter(SqliteConnection connection, User? actor, IEnumerable<string> keys)
    {
        if (_permissions is null) throw new ValidationException("Settings permissions are not available.");
        // Resolve identity and the first gate together on this connection. For write callers the
        // Database.Read used by Can borrows this exact transaction connection.
        var keyList = keys.ToArray();
        var module = keyList.Length > 0 && keyList.All(IsCloudConfiguration) ? Modules.Sync
            : keyList.Length > 0 && keyList.All(IsBackupSchedule) ? Modules.Backup
            : keyList.Length == 1 && keyList[0] == "printer.autoPrint" ? Modules.Pos : Modules.Settings;
        var current = SnapshotReadAccess.Require(_db, connection, _permissions, actor, module, Modules.Settings);
        if (keyList.Any(IsCloudConfiguration) && !_permissions.Can(current, Modules.Sync))
            throw new ValidationException("You do not have permission to change cloud configuration.");
        return current;
    }

    private static bool RequiresOwner(string key) => key == Area11.Core.Models.PhysicalAuditLocationLabels.SettingKey
        || key == "stock.view"
        || key.StartsWith("security.", StringComparison.Ordinal)
        || key is "discount.billBasis" or "appearance.iconFileName" or "appearance.theme" or AppThemes.AccentKey
            or "brand.appName" or "lockdown.focusGuard"
            or "lockdown.fullscreen"
            or "startup.mode" or "discount.maxPercentCashier" or "discount.maxPercentManager" or MasterFoundationSettings.ProfitShowMargins;

    // Workbook applies prevalidated settings within its existing ONE transaction, never via nested Tx.
    internal void RequireBulkWriter(SqliteConnection connection, User? actor, IEnumerable<string> keys)
    {
        var keyList = keys.ToArray();
        RequireWriter(connection, actor, keyList);
        if (keyList.Any(RequiresOwner)) OwnerAccess.Require(_db, connection, actor);
    }

    private static bool IsCloudConfiguration(string key) => key is
        "sync.enabled" or "sync.url" or "sync.key" or "sync.table" or "sync.shopId" or "sync.automaticEnabled" or "sync.automaticMinutes";
    private static bool IsBackupSchedule(string key) => key is "backup.autoEnabled" or "backup.everyHours" or "backup.keep";

    /// <summary>Read only the requested edit keys through one authorized snapshot,not the cache.
    /// Key presence and exact persisted JSON are fingerprinted;runtime counters are not included unless requested.</summary>
    public ServiceResult<SettingsEditForm> LoadEditForm(User? actor, IEnumerable<string> keys)
    {
        var selected = keys.Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        if (selected.Length == 0 || selected.Any(k => !Defaults.ContainsKey(k) || k == AuthService.RecoveryWordKey))
            return ServiceResult<SettingsEditForm>.Fail("Choose known, non-recovery settings to edit.");
        try
        {
            return _db.Snapshot(connection =>
            {
                RequireWriter(connection, actor, selected);
                var values = new Dictionary<string, string>(StringComparer.Ordinal);
                var baselines = new Dictionary<string, string>(StringComparer.Ordinal);
                var hasCloudKey = false;
                foreach (var key in selected)
                {
                    var raw = _db.QuerySingle<string>(connection, "SELECT value FROM settings WHERE key=@key;", new { key });
                    baselines[key] = SettingFingerprint(connection, key);
                    if (key == SyncService.KeyKey)
                    {
                        try { hasCloudKey = !string.IsNullOrWhiteSpace(JsonSerializer.Deserialize<string>(raw ?? Defaults[key])); }
                        catch (JsonException) { hasCloudKey = false; }
                    }
                    else values[key] = raw ?? Defaults[key];
                }
                return ServiceResult<SettingsEditForm>.Success(new SettingsEditForm(_db, values, baselines, hasCloudKey));
            });
        }
        catch (ValidationException exception) { return ServiceResult<SettingsEditForm>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Settings edit form could not be read.", exception);
            return ServiceResult<SettingsEditForm>.Fail("Settings could not be loaded. Refresh before editing.");
        }
    }

    private string SettingFingerprint(SqliteConnection connection, string key) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
            _db.Fingerprint(connection, "SELECT key,value FROM settings WHERE key=@entity;", 0, key))));

    private void RequireEdit(SqliteConnection connection, SettingsEditForm expected, IEnumerable<string> keys)
    {
        _db.RequireWriteTransaction(connection);
        if (!ReferenceEquals(expected.Database, _db))
            throw new ValidationException("Settings changed or belong to another editor. Nothing from this save was stored. Refresh and review.");
        foreach (var key in keys.Distinct(StringComparer.Ordinal))
            if (!expected.Baselines.TryGetValue(key, out var old) || old != SettingFingerprint(connection, key))
                throw new ValidationException("Settings changed after this form was loaded. Nothing from this save was stored. Refresh and review.");
    }

    internal ServiceResult CheckStartupEdit(User actor, SettingsEditForm expected)
    {
        try
        {
            _db.Tx(connection =>
            {
                OwnerAccess.Require(_db, connection, actor);
                RequireWriter(connection, actor, new[] { StartupService.ModeKey });
                RequireEdit(connection, expected, new[] { StartupService.ModeKey });
                return true;
            });
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Startup edit state could not be checked.", exception);
            return ServiceResult.Fail("Startup settings could not be checked. Refresh first.");
        }
    }

    /// <summary>Checked form path. Imperative Set/SetMany callers remain distinct from loaded edits.</summary>
    public ServiceResult SaveEditForm(IReadOnlyDictionary<string, object?> values, User? actor, SettingsEditForm? expected) =>
        expected is null ? ServiceResult.Fail("Load Settings again before saving this form.") : SetMany(values, actor, expected);

    /// <summary>Owner-visible change: old → new is written into the black box.</summary>
    public ServiceResult Set(string key, object? value, User? actor, SettingsEditForm? expected = null) =>
        SetMany(new Dictionary<string, object?> { [key] = value }, actor, expected);

    /// <summary>
    /// Saves several settings as ONE transaction: either every value is stored or none is.
    /// The Settings screen edits a dozen fields at once, and half a page of saved values would be
    /// worse than a refusal (the paper width could change while the copy count does not).
    /// </summary>
    public ServiceResult SetMany(IReadOnlyDictionary<string, object?> values, User? actor, SettingsEditForm? expected = null)
    {
        if (TestDataRuntime.IsActive && values.Keys.Any(key =>
                key == StartupService.ModeKey || key == FocusGuardService.GuardKey || key == FocusGuardService.FullscreenKey))
            return new ServiceResult
            {
                Error = "TEST DATA mode never changes startup, screen-lock or fullscreen settings.",
                NoCommitConfirmed = true
            };
        if (TestDataRuntime.IsActive && values.Keys.Any(IsSessionTelemetryKey))
            return new ServiceResult
            {
                Error = "TEST DATA mode does not write session telemetry.",
                NoCommitConfirmed = true
            };
        if (values.ContainsKey(AuthService.RecoveryWordKey))
            return ServiceResult.Fail("The recovery word must use the owner-only secret settings path.");
        if (values.TryGetValue("discount.billBasis", out var billBasis))
        {
            if (!IsCurrentOwner(actor)) return ServiceResult.Fail("Only the owner can change the default discount basis.");
            if (billBasis is not string basis || basis is not ("profit" or "retail"))
                return ServiceResult.Fail("Choose profit or retail for the bill discount basis.");
        }
        if (values.TryGetValue("discount.blockBelowCost", out var belowCost) && belowCost is not true)
            return ServiceResult.Fail("Selling below purchase cost is not allowed for any role.");

        // Labels can also be saved as part of the Settings screen's larger atomic dictionary. Guard
        // that real path here as well as AppLabelService.Save, so a direct Core caller cannot bypass
        // the Settings permission. A manually constructed service without permissions fails closed.
        if (values.Keys.Any(key => key.StartsWith("labels.", StringComparison.Ordinal))
            && _permissions?.Can(actor, Modules.Settings) != true)
        {
            return ServiceResult.Fail("You are not allowed to change the application labels.");
        }

        if (values.ContainsKey("appearance.productPhotoSize")
            && _permissions?.Can(actor, Modules.Settings) != true)
        {
            return ServiceResult.Fail("You are not allowed to change the product photo size.");
        }

        if (values.ContainsKey("appearance.iconFileName") && actor?.IsOwner != true)
        {
            return ServiceResult.Fail("Only the owner can change the application icon.");
        }

        if (values.ContainsKey("appearance.theme") && actor?.IsOwner != true)
        {
            return ServiceResult.Fail("Only the owner can change the application appearance.");
        }

        if (values.ContainsKey(DashboardLayouts.Key) && actor?.IsOwner != true)
            return ServiceResult.Fail("Only the owner can change the dashboard layout.");

        if (values.ContainsKey("pos.searchLayout") && actor?.IsOwner != true)
        {
            return ServiceResult.Fail("Only the owner can change the POS layout.");
        }

        if (values.ContainsKey("lockdown.focusGuard") && actor?.IsOwner != true)
        {
            return ServiceResult.Fail("Only the owner can change the screen lock.");
        }

        if (values.ContainsKey("lockdown.fullscreen") && actor?.IsOwner != true)
        {
            return ServiceResult.Fail("Only the owner can change the full screen.");
        }

        // Owner's word (Nov 2026, reverses D-77): the window title shows his own app name.
        if (values.TryGetValue("brand.appName", out var appName))
        {
            if (actor?.IsOwner != true)
            {
                return ServiceResult.Fail("Only the owner can change the application name.");
            }

            var clean = appName?.ToString()?.Trim() ?? string.Empty;

            if (clean.Length == 0 || clean.Length > 40)
            {
                return ServiceResult.Fail("The application name must be 1 to 40 letters.");
            }
        }

        var ownerOnly = values.Keys.Any(RequiresOwner);
        if (ownerOnly && !IsCurrentOwner(actor))
            return ServiceResult.Fail("Only the active owner can change these protected settings.");

        var preparation = PrepareBulk(values);
        if (!preparation.Ok || preparation.Value is null)
        {
            return ServiceResult.Fail(preparation.Error ?? "The settings could not be validated.");
        }

        var prepared = preparation.Value;
        var outcome = new TransactionOutcome();
        var committed = false;
        SettingsEditForm? savedForm = null;

        try
        {
            _db.Tx(connection =>
            {
                var writer = RequireWriter(connection, actor, values.Keys);
                if (ownerOnly) OwnerAccess.Require(_db, connection, actor);
                // Cloud enable/configuration depends on the masked credential too,even if not replaced.
                var checkedKeys = values.Keys.Concat(values.Keys.Any(IsCloudConfiguration)
                    ? new[] { SyncService.KeyKey } : Array.Empty<string>());
                if (expected is not null) RequireEdit(connection, expected, checkedKeys);
                foreach (var pair in values)
                {
                    var json = prepared[pair.Key];

                    var old = _db.Scalar(connection,
                        "SELECT value FROM settings WHERE key = @key;", new { key = pair.Key })?.ToString();

                    _db.Execute(connection, @"
INSERT INTO settings(key, value, updated_at) VALUES(@key, @value, @at)
ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_at = excluded.updated_at;",
                        new { key = pair.Key, value = json, at = Clock.Now() });

                    // New cloud credentials must never be copied into audit old/new payloads.
                    // Existing historical audit rows are deliberately not rewritten.
                    var secret = pair.Key == SyncService.KeyKey;
                    _audit.Record(connection, writer, "Settings", "settings_change", "settings", pair.Key,
                        secret ? "{\"secret\":\"not disclosed\"}" : old,
                        secret ? "{\"secret\":\"changed\"}" : json);
                }
                if (expected is not null)
                {
                    var baselines = values.Keys.ToDictionary(k => k, k => SettingFingerprint(connection, k), StringComparer.Ordinal);
                    var visible = prepared.Where(p => p.Key != SyncService.KeyKey).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
                    bool? hasKey = values.ContainsKey(SyncService.KeyKey)
                        ? !string.IsNullOrWhiteSpace(values[SyncService.KeyKey]?.ToString()) : null;
                    // Rebase ONLY written keys. Never bless a concurrent change in untouched form fields.
                    savedForm = expected.WithSaved(visible, baselines, hasKey);
                }
                return true;
            }, outcome);
            committed = true;

            lock (_gate)
            {
                foreach (var pair in values)
                {
                    _cache[pair.Key] = prepared[pair.Key];
                }
            }

            return new ServiceResult { Ok = true, SettingsEdit = savedForm };
        }
        catch (ValidationException exception)
        {
            return new ServiceResult { Error = outcome.NoCommitConfirmed ? exception.Message
                : "Settings save is unconfirmed. Refresh and verify before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error($"Settings could not be saved ({string.Join(", ", values.Keys)}).", exception);
            return new ServiceResult { Error = committed ? "SAVED. Settings were stored but local refresh failed. Reopen Settings."
                : outcome.NoCommitConfirmed ? "Settings were not saved; no commit was made."
                : "Settings save is unconfirmed. Refresh and verify before retrying.", NoCommitConfirmed = !committed && outcome.NoCommitConfirmed };
        }
    }

    internal static IEnumerable<string> WorkbookEditKeys(IEnumerable<string> keys)
    {
        var selected = keys.ToHashSet(StringComparer.Ordinal);
        if (selected.Overlaps(new[] { "discount.maxPercentCashier", "discount.maxPercentManager" }))
            selected.UnionWith(new[] { "discount.maxPercentCashier", "discount.maxPercentManager" });
        if (selected.Overlaps(new[] { "supplier.returnCutoffDays", "supplier.returnAlertDays" }))
            selected.UnionWith(new[] { "supplier.returnCutoffDays", "supplier.returnAlertDays" });
        return selected;
    }

    internal void RequireWorkbookEdit(SqliteConnection connection, SettingsEditForm? expected, IEnumerable<string> keys)
    {
        if (expected is null) throw new ValidationException("Preview the workbook again before applying Settings.");
        RequireEdit(connection, expected, WorkbookEditKeys(keys));
    }

    // Preflight before icon file I/O;the final Set repeats auth+CAS under its own write transaction.
    // This operation writes no shop data,so even a failed preflight COMMIT cannot save an icon.
    internal ServiceResult CheckIconEdit(User? actor, SettingsEditForm? expected)
    {
        try
        {
            _db.Tx(connection =>
            {
                OwnerAccess.Require(_db, connection, actor);
                RequireWriter(connection, actor, new[] { IconAssetService.Key });
                if (expected is null) throw new ValidationException("Refresh Settings before changing the icon.");
                RequireEdit(connection, expected, new[] { IconAssetService.Key });
                return true;
            });
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return new ServiceResult { Error = exception.Message, NoCommitConfirmed = true }; }
        catch (Exception exception)
        {
            _log.Error("Icon edit state could not be checked.", exception);
            return new ServiceResult { Error = "Icon settings could not be checked. Refresh before changing the icon.", NoCommitConfirmed = true };
        }
    }

    internal bool HardwareBaselineRequired => _db.Sessions.Enabled;

    // Fixed hardware record only: five values and ONE audit share the checked transaction.
    // Printer dependencies are compared too,although this operation never writes them.
    internal ServiceResult SaveHardwareTest(User? actor, HardwareReport report, SettingsEditForm expected)
    {
        var outcome = new TransactionOutcome();
        var committed = false;
        try
        {
            var values = new Dictionary<string, object?>
            {
                [HardwareService.SettingAt] = report.CheckedAt,
                [HardwareService.SettingBy] = report.CheckedBy,
                [HardwareService.SettingNote] = report.Note ?? string.Empty,
                [HardwareService.SettingWidth] = report.CheckedWidthMm,
                [HardwareService.SettingPassed] = string.Join(",", report.Checks.Where(c => c.Passed)
                    .Select(c => c.Key).OrderBy(k => k, StringComparer.Ordinal))
            };
            var prepared = values.ToDictionary(p => p.Key, p => JsonSerializer.Serialize(p.Value), StringComparer.Ordinal);
            var next = _db.Tx(connection =>
            {
                var writer = RequireWriter(connection, actor, HardwareService.EditKeys);
                RequireEdit(connection, expected, HardwareService.EditKeys);
                foreach (var pair in prepared)
                    _db.Execute(connection, @"
INSERT INTO settings(key,value,updated_at) VALUES(@key,@value,@at)
ON CONFLICT(key) DO UPDATE SET value=excluded.value,updated_at=excluded.updated_at;",
                        new { key = pair.Key, value = pair.Value, at = Clock.Now() });
                _audit.Record(connection, writer, Modules.Settings, "hardware_test", details: report.SummaryText);
                var baselines = prepared.Keys.ToDictionary(k => k, k => SettingFingerprint(connection, k), StringComparer.Ordinal);
                return expected.WithSaved(prepared, baselines, null);
            }, outcome);
            committed = true;
            lock (_gate) foreach (var pair in prepared) _cache[pair.Key] = pair.Value;
            return new ServiceResult { Ok = true, SettingsEdit = next };
        }
        catch (ValidationException exception)
        {
            return new ServiceResult { Error = outcome.NoCommitConfirmed ? exception.Message
                : "Hardware result saving is unconfirmed. Refresh and verify before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("Hardware result saving did not finish.", exception);
            return new ServiceResult { Error = committed ? "SAVED. Hardware result stored but local refresh failed. Reopen Hardware."
                : outcome.NoCommitConfirmed ? "Hardware result was not saved; no commit was made."
                : "Hardware result saving is unconfirmed. Refresh and verify before retrying.", NoCommitConfirmed = !committed && outcome.NoCommitConfirmed };
        }
    }

    internal ServiceResult SaveRecoveryHash(User actor, string hash) =>
        SaveRecoveryHashCore(actor, hash, null, checkedEdit: false);

    internal ServiceResult SaveRecoveryHash(User actor, string hash, EditVersion? expected) =>
        SaveRecoveryHashCore(actor, hash, expected, checkedEdit: true);

    private ServiceResult SaveRecoveryHashCore(User actor, string hash, EditVersion? expected, bool checkedEdit)
    {
        var outcome = new TransactionOutcome();
        RecoveryEditForm? committedForm = null;
        try
        {
            var json = JsonSerializer.Serialize(hash);
            var next = _db.Tx(connection =>
            {
                var owner = OwnerAccess.Require(_db, connection, actor);
                if (checkedEdit)
                {
                    if (expected is null) throw new ValidationException("The recovery editor changed or was not loaded. Refresh and review.");
                    EditConcurrency.Require(_db, connection, "recovery_word", 0, expected);
                }
                _db.Execute(connection, @"
INSERT INTO settings(key, value, updated_at) VALUES(@key, @value, @at)
ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_at = excluded.updated_at;",
                    new { key = AuthService.RecoveryWordKey, value = json, at = Clock.Now() });
                _audit.Record(connection, owner, "Auth", "recovery_word_changed",
                    details: hash.Length == 0 ? "back to the factory word" : "changed");
                return CaptureRecoveryEdit(connection);
            }, outcome);
            committedForm = next; // Only an acknowledged Tx result can reach the cache/UI.
            lock (_gate) { _cache[AuthService.RecoveryWordKey] = json; }
            return RecoverySaved(next);
        }
        catch (Exception exception)
        {
            if (exception is not ValidationException) _log.Error("The recovery word save did not finish.", exception);
            if (committedForm is not null)
                return RecoverySaved(committedForm, "SAVED. The recovery word was stored but local refresh failed. Refresh and verify.");
            return new ServiceResult
            {
                Error = !outcome.NoCommitConfirmed ? "Recovery word saving is unconfirmed. Refresh and verify before retrying."
                    : exception is ValidationException ? exception.Message : "The recovery word was not saved; no commit was made.",
                NoCommitConfirmed = outcome.NoCommitConfirmed
            };
        }
    }

    private static ServiceResult RecoverySaved(RecoveryEditForm next, params string[] warnings) =>
        new() { Ok = true, RecoveryEdit = next, EditVersion = next.EditVersion, Warnings = warnings };

    internal ServiceResult<RecoveryEditForm> LoadRecoveryEditForm(User? actor)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                OwnerAccess.Require(_db, connection, actor);
                return ServiceResult<RecoveryEditForm>.Success(CaptureRecoveryEdit(connection));
            });
        }
        catch (ValidationException exception) { return ServiceResult<RecoveryEditForm>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The recovery word editor could not be loaded.", exception);
            return ServiceResult<RecoveryEditForm>.Fail("The recovery word editor could not be loaded. Refresh before editing.");
        }
    }

    private RecoveryEditForm CaptureRecoveryEdit(SqliteConnection connection)
    {
        var raw = _db.QuerySingle<string>(connection, "SELECT value FROM settings WHERE key=@key;", new { key = AuthService.RecoveryWordKey });
        var hash = raw is null ? string.Empty : JsonSerializer.Deserialize<string>(raw) ?? string.Empty;
        return new RecoveryEditForm(hash.Trim().Length == 0, EditConcurrency.Capture(_db, connection, "recovery_word", 0));
    }

    private bool IsCurrentOwner(User? actor)
    {
        if (actor is not { IsOwner: true, Active: true } || actor.Id <= 0) return false;
        try
        {
            _db.Sessions.Require(actor);
            using var connection = _db.Open();
            return _db.QuerySingle<User>(connection,
                "SELECT id, name, role, active FROM users WHERE id = @id;", new { id = actor.Id })
                is { IsOwner: true, Active: true };
        }
        catch (Exception exception)
        {
            _log.Error("The owner account could not be verified for pricing settings.", exception);
            return false;
        }
    }

    /// <summary>
    /// Validates and serialises settings without opening a transaction. The native workbook preview
    /// uses this exact same guard, then applies the prepared values inside the workbook's ONE database
    /// transaction. It is internal so an arbitrary UI cannot bypass the normal permission path.
    /// </summary>
    internal ServiceResult<IReadOnlyDictionary<string, string>> PrepareBulk(
        IReadOnlyDictionary<string, object?> values, SqliteConnection? connection = null)
    {
        var prepared = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var pair in values)
        {
            if (!Defaults.ContainsKey(pair.Key))
            {
                return ServiceResult<IReadOnlyDictionary<string, string>>.Fail($"Unknown setting '{pair.Key}'.");
            }

            if (pair.Key == "discount.billBasis" && pair.Value is not ("profit" or "retail"))
                return ServiceResult<IReadOnlyDictionary<string, string>>.Fail("Choose profit or retail for the bill discount basis.");
            if (pair.Key == "discount.blockBelowCost" && pair.Value is not true)
                return ServiceResult<IReadOnlyDictionary<string, string>>.Fail("Purchase-cost protection cannot be disabled.");
            var refusal = Guard(pair.Key, pair.Value, values, connection);
            if (refusal is not null)
            {
                return ServiceResult<IReadOnlyDictionary<string, string>>.Fail(refusal);
            }

            prepared[pair.Key] = Serialise(pair.Key, pair.Value);
        }

        return ServiceResult<IReadOnlyDictionary<string, string>>.Success(prepared);
    }

    /// <summary>The text of a setting exactly as it was typed, trimmed - never null.</summary>
    private static string TextValue(object? value) => (value as string ?? string.Empty).Trim();

    /// <summary>
    /// A name that will be part of a URL and of the cloud row's key: letters, digits and `_`, plus `-`
    /// for the shop id. An empty name is allowed - it simply means "not set up yet".
    /// </summary>
    private static string? CleanName(string name, string what, bool allowDash, int maxLength)
    {
        if (name.Length > maxLength)
        {
            return what + " cannot be longer than "
                + maxLength.ToString(CultureInfo.InvariantCulture) + " characters.";
        }

        foreach (var character in name)
        {
            var allowed = char.IsLetterOrDigit(character)
                          || character == '_'
                          || (allowDash && character == '-');

            if (!allowed)
            {
                return what + " can only use letters, digits, _ "
                    + (allowDash ? "and - (no spaces)." : "(no spaces).");
            }
        }

        return null;
    }

    /// <summary>
    /// Turns what a caller handed to <see cref="SetMany"/> into the text the settings row keeps.
    ///
    /// Why every key is not simply serialised: `expiry.levels` is a JSON **array**, and `Guard`
    /// deliberately accepts it both as three objects (the Settings page) and as JSON text (an import,
    /// a hand-edited file, an older test). Serialising the text turned it into a *quoted string*
    /// (`"[\{...\}]"`), `ExpiryLevels.Read` could not parse that, and the shop silently went back to
    /// 365 / 180 / 90 - the owner's PC reported it as "expected 0, got 1" on the home screen.
    /// A quiet fallback to a default is the worst kind of bug: nothing looks broken.
    /// </summary>
    private static string Serialise(string key, object? value)
    {
        // AppLabelService already trims its own writes; keep the direct SettingsService route just
        // as strict so the stored value and its old/new audit match the text the shell displays.
        if (key.StartsWith("labels.", StringComparison.Ordinal))
        {
            return JsonSerializer.Serialize(TextValue(value), Json.WriterOptions);
        }

        if (key == "expiry.levels")
        {
            var bands = value switch
            {
                string text => ExpiryLevels.ParseBands(text),
                JsonElement element => ExpiryLevels.ParseBands(element.GetRawText()),
                IEnumerable<ExpiryBand> list => list.ToList(),
                _ => null
            };

            if (bands is not null && bands.Count > 0)
            {
                return JsonSerializer.Serialize(bands, Json.WriterOptions);
            }
        }

        if (key == AppThemes.AccentKey && AppThemes.TryNormalizeAccent(TextValue(value), out var accent))
            return JsonSerializer.Serialize(accent, Json.WriterOptions);

        return JsonSerializer.Serialize(value, Json.WriterOptions);
    }

    /// <summary>
    /// The few keys where a wrong number breaks the shop. The screen is not the only doorway into
    /// this service, so the rule lives here (D-26: a printed receipt cannot be un-printed).
    /// </summary>
    private string? Guard(string key, object? value, IReadOnlyDictionary<string, object?> incoming, SqliteConnection? connection = null)
    {
        double Other(string otherKey, double fallback)
        {
            if (incoming.TryGetValue(otherKey, out var provided) && ToNumber(provided) is { } providedNumber)
            {
                return providedNumber;
            }

            if (connection is null) return GetDouble(otherKey, fallback);
            var raw = _db.QuerySingle<string>(connection, "SELECT value FROM settings WHERE key=@key;", new { key = otherKey });
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var current) ? current : fallback;
        }

        if (key.StartsWith("labels.", StringComparison.Ordinal))
        {
            return AppLabelService.GuardSetting(key, value);
        }

        var number = ToNumber(value);

        switch (key)
        {
            case "appearance.theme":
                // Retained as a compatibility setting for shops that previously chose Light or Dark.
                return AppThemes.IsKnownKey(TextValue(value))
                    ? null : "Choose one of the available appearances (Chai Naan, Marigold, Neem or Neel; Light or Dark).";

            case AppThemes.AccentKey:
                return AppThemes.TryNormalizeAccent(TextValue(value), out _)
                    ? null : "Enter a six-digit hex accent such as #9A3412.";

            case "appearance.iconFileName":
                var iconName = TextValue(value);
                return iconName.Length == 0 || (iconName.Length == 48
                    && iconName.StartsWith("area11-icon-", StringComparison.Ordinal)
                    && iconName.EndsWith(".ico", StringComparison.Ordinal)
                    && Guid.TryParseExact(iconName.Substring(12, 32), "N", out _))
                    ? null : "The application icon name is invalid.";

            case DashboardLayouts.Key:
                return DashboardLayouts.IsValid(TextValue(value)) ? null : "Choose dashboard layout 01, 03 or 09.";

            case "pos.searchLayout":
                return TextValue(value) is "side" or "dropdown" or "fullscreen"
                    ? null : "Choose one of the three POS layouts (side, dropdown or fullscreen).";

            case Area11.Core.Models.PhysicalAuditLocationLabels.SettingKey:
                return Area11.Core.Models.PhysicalAuditLocationLabels.IsValidOrder(TextValue(value))
                    ? null : "Choose Column first (A-3) or Row first (3-A) for location labels.";

            case "stock.view":
                return TextValue(value) is "list" or "boxes"
                    ? null : "Choose the table or the boxes for the medicine list.";

            case "appearance.productPhotoSize":
                return TextValue(value) is "medium" or "large"
                    ? null : "Choose medium or large product photos.";

            case "printer.width":
                return number is 58 or 80 ? null : "The paper width must be 58 or 80 mm.";

            case "expiry.levels":
            {
                // The screen sends the three bands as objects, so they are stored exactly like the
                // shipped default (an array of level/days/color/label). Older or hand-edited text
                // still arrives as a JSON string, so both shapes are checked.
                var bands = value switch
                {
                    string json => ExpiryLevels.ParseBands(json),
                    JsonElement element => ExpiryLevels.ParseBands(element.GetRawText()),
                    IEnumerable<ExpiryBand> list => list.ToList(),
                    _ => new List<ExpiryBand>()
                };

                return ExpiryLevels.IsDistinct(bands)
                    ? null
                    : "The three expiry levels must be three different numbers of days, all above zero.";
            }

            case "printer.copies":
                return number is >= 1 and <= 3 ? null : "The number of copies must be 1, 2 or 3.";

            case "printer.bulkFormat":
                var bulkFormat = TextValue(value);
                return bulkFormat is MasterFoundationSettings.SeparateReceipts or MasterFoundationSettings.A4List
                    ? null
                    : "Choose separate receipts or an A4 list for bulk printing.";

            case "whatsapp.exportDirectory":
                var exportDirectory = TextValue(value);
                return exportDirectory.Length <= 260 && !exportDirectory.Any(char.IsControl)
                    ? null
                    : "The WhatsApp PDF folder must be one path of 260 characters or fewer.";

            case "discount.maxPercentCashier":
            case "discount.maxPercentManager":
            {
                if (number is null or < 0 or > 100)
                {
                    return "A discount limit is a percentage between 0 and 100.";
                }

                var cashier = key == "discount.maxPercentCashier" ? number.Value : Other("discount.maxPercentCashier", 5);
                var manager = key == "discount.maxPercentManager" ? number.Value : Other("discount.maxPercentManager", 20);

                return cashier <= manager
                    ? null
                    : "A cashier cannot be allowed a bigger discount than a manager.";
            }

            case "supplier.returnCutoffDays":
            case "supplier.returnAlertDays":
            {
                // Two numbers that only make sense together: the reminder must start before the
                // supplier's last day, otherwise the alert can never appear.
                if (number is null or < 1 or > 3650)
                {
                    return "The supplier return window is a number of days between 1 and 3650.";
                }

                var cutoff = key == "supplier.returnCutoffDays"
                    ? number.Value
                    : Other("supplier.returnCutoffDays", 90);

                var alert = key == "supplier.returnAlertDays"
                    ? number.Value
                    : Other("supplier.returnAlertDays", 180);

                return alert > cutoff
                    ? null
                    : "The reminder must start earlier than the supplier's cutoff (for example 180 and 90 days).";
            }

            case "advance.customer.enabled":
            case "advance.supplier.enabled":
                return IsBooleanFlag(value)
                    ? null
                    : "Advance controls must be switched on or off.";

            case "advance.customer.maxRupees":
            case "advance.supplier.maxRupees":
                return number is >= 0 and <= 1_000_000_000_000
                       && (decimal)number.Value == decimal.Round((decimal)number.Value, 2, MidpointRounding.AwayFromZero)
                    ? null : "An advance cap must be Rs 0 or more, up to two decimal places.";

            case "returns.maxDays":
                return number is >= 0 and <= 3650 && number.Value == Math.Floor(number.Value)
                    ? null : "The original-bill return window must be 0 to 3650 whole days; 0 means no age limit.";

            case "returns.prMaxPerReturnRupees":
            case "returns.prDailyPerCashierRupees":
                return number is >= 0 and <= 1_000_000_000_000
                       && (decimal)number.Value == decimal.Round((decimal)number.Value, 2, MidpointRounding.AwayFromZero)
                    ? null : "A no-bill refund limit must be Rs 0 or more, up to two decimal places.";

            case "returns.prSameCustomerDays":
                return number is >= 0 and <= 365 && number.Value == Math.Floor(number.Value)
                    ? null : "The repeated no-bill-return warning window must be 0 to 365 whole days.";

            case "tax.percent":
                return number is >= 0 and <= 100 ? null : "The tax rate must be between 0 and 100 percent.";

            case "security.pinLength":
                return number is >= 3 and <= 8 ? null : "The PIN length must be between 3 and 8 digits.";

            case "bill.numberPadding":
                return number is >= 1 and <= 8 ? null : "The bill number needs 1 to 8 digits.";

            case "bill.roundTo":
                return number is >= 0 and <= 1000 ? null : "The round-off step must be between 0 and 1000 paisa.";

            // Backup (F-36): a zero-hour interval would make a zip on every sign-in, and keeping zero
            // backups would delete today's file. Both are refused here, not only hidden on the page.
            case "backup.everyHours":
                return number is >= 1 and <= 720
                    ? null
                    : "The automatic backup interval must be between 1 and 720 hours (30 days).";

            case "backup.keep":
                return number is >= 1 and <= 500
                    ? null
                    : "Keep between 1 and 500 automatic backups.";

            // Cloud sync (F-48). The address becomes a URL and the table and shop id become parts of a
            // request and of a row key, so they are checked here and not only on the screen: a shop name
            // typed with a space into `sync.shopId` would silently push under a different key every time.
            case "sync.url":
            {
                var address = TextValue(value);

                return address.Length == 0
                       || address.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                       || address.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : "The cloud address must start with https:// (or http:// on your own network).";
            }

            case "sync.table":
                return CleanName(TextValue(value), "The table name", allowDash: false, 63);

            case "sync.shopId":
                return CleanName(TextValue(value), "The shop id", allowDash: true, 64);

            case "sync.automaticMinutes":
                return number is >= 5 and <= 1440 && number.Value == Math.Floor(number.Value)
                    ? null
                    : "Automatic sync must be a whole number of minutes from 5 to 1440.";

            // Session (v0.35.0, D-92). The idle limit must be one of the choices printed on the page:
            // a number typed wrongly (200) would silently become "never", which is the exact fault the
            // rule exists to prevent. 0 is allowed and means "only the 12-hour limit".
            case "session.idleHours":
                return number is 0 or 1 or 2 or 4 or 6 or 12
                    ? null
                    : "The sign-out time must be 1, 2, 4, 6 or 12 hours (or 0 for the 12-hour limit only).";

            // Startup and close (Portion 16). Three words only: anything else would silently become
            // manual on read, and a mode that silently changes itself is worse than a refusal.
            case "startup.mode":
                return TextValue(value) is "manual" or "auto" or "protected"
                    ? null
                    : "The startup mode must be manual, auto or protected.";

            default:
                return null;
        }
    }

    private static bool IsBooleanFlag(object? value) => value switch
    {
        bool => true,
        int number => number is 0 or 1,
        long number => number is 0 or 1,
        short number => number is 0 or 1,
        decimal number => number is 0m or 1m,
        double number => number is 0d or 1d,
        float number => number is 0f or 1f,
        JsonElement element when element.ValueKind is JsonValueKind.True or JsonValueKind.False => true,
        JsonElement element when element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out var number) => number is 0 or 1,
        _ => false
    };

    private static double? ToNumber(object? value)
    {
        switch (value)
        {
            case null:
                return null;
            case bool:
                return null;
            case double d:
                return d;
            case float f:
                return f;
            case decimal m:
                return (double)m;
            case int i:
                return i;
            case long l:
                return l;
            case short sh:
                return sh;
        }

        return double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
    }

    /// <summary>
    /// Reads a counter on the caller's connection and inside its immediate transaction. A second
    /// settings instance must see the committed database value, not the copy it cached at startup;
    /// repeated numbers inside one transaction must also see the earlier uncommitted increment.
    /// </summary>
    internal long ReadCounter(SqliteConnection connection, string key)
    {
        if (!Defaults.ContainsKey(key))
        {
            throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown counter setting.");
        }

        var raw = Convert.ToString(_db.Scalar(connection,
            "SELECT value FROM settings WHERE key = @key;", new { key }), CultureInfo.InvariantCulture);

        return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;
    }

    /// <summary>
    /// Counter advance used by the numbering service. Deliberately NOT audited: one audit row
    /// per printed bill would bury the real events in the black box. The cache is deliberately not
    /// changed: the caller's transaction may roll back, and a memory write cannot roll back with it.
    /// Every counter read therefore goes through <see cref="ReadCounter"/> on the live connection.
    /// </summary>
    internal void WriteCounter(SqliteConnection connection, string key, long value)
    {
        if (!Defaults.ContainsKey(key))
        {
            throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown counter setting.");
        }

        var json = value.ToString(CultureInfo.InvariantCulture);

        _db.Execute(connection, @"
INSERT INTO settings(key, value, updated_at) VALUES(@key, @value, @at)
ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_at = excluded.updated_at;",
            new { key, value = json, at = Clock.Now() });
    }

    private static Dictionary<string, string> BuildDefaults()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);

        void Text(string key, string value) => map[key] = JsonSerializer.Serialize(value);
        void Number(string key, double value) => map[key] = value.ToString("0.################", CultureInfo.InvariantCulture);
        void Flag(string key, bool value) => map[key] = value ? "true" : "false";
        void Raw(string key, string json) => map[key] = json;

        // ---- Printer (D-05, D-23). An empty printer.name means "the Windows default printer". ----
        Text("printer.name", string.Empty);
        Number("printer.width", 58);
        Flag("printer.autoCut", true);
        Number("printer.copies", 1);
        Flag("printer.autoPrint", true);
        // Master Phase 1 contracts. Phase 5 owns the actual individual/bulk print actions.
        Flag("printer.defaultBulk", false);
        Text("printer.bulkFormat", MasterFoundationSettings.SeparateReceipts);
        Flag("sale.successPopup", true);

        // The hardware test (F-46): the owner's ticks, the date, the person and the paper width they
        // belong to. Five plain settings, so a shop that upgrades reads the same words a new shop does.
        Text("hardware.testedAt", string.Empty);
        Text("hardware.testedBy", string.Empty);
        Text("hardware.note", string.Empty);
        Number("hardware.testedWidth", 0);
        Text("hardware.passed", string.Empty);

        // Medium and large are deliberately bounded so product grids remain usable.
        Text("appearance.productPhotoSize", "medium");
        Text("appearance.iconFileName", string.Empty);
        // The owner-chosen appearance. Chai Naan Light is the current release default; older
        // White Rose/Black Rose/Jasmine/Flora/Lagoon/Sodalite/Poppy/Dogwood keys remain readable without a read-side rewrite.
        Text("appearance.theme", "chai-naan-light");
        Text(AppThemes.AccentKey, AppThemes.DefaultAccentHex);
        // Counter search placement (owner, 2026-12-02): "side" keeps the approved reserved side pane
        // (the shipping default). The two top-search choices are owner-selected at runtime and are
        // read fresh every time the counter view loads, so a saved choice survives a restart.
        Text(DashboardLayouts.Key, DashboardLayouts.Default);
        Text("pos.searchLayout", "side");

        // Owner, 2026-11-30: the stock list can be read as a table or as a wall of boxes. Table is the
        // default because it is what every existing user already knows; the choice is per shop.
        Text("stock.view", "list");
        // One app-wide physical-location label rule. Column-first is the shipped default (A-3 / CA-11).
        Text(Area11.Core.Models.PhysicalAuditLocationLabels.SettingKey, Area11.Core.Models.PhysicalAuditLocationLabels.ColumnFirst);

        // ---- Store and branding (E-02, E-03) ----
        Text("store.name", "Area11 Pharmacy");
        Text("store.address", string.Empty);
        Text("store.phone", string.Empty);
        Text("store.footerNote", "Thank you for your visit.");
        Text("store.terms", "Medicines are returnable within 7 days with the original receipt.");
        // Seed only for a new shop. Existing customized values are never replaced by a release bump.
        Text("brand.appName", BuildInfo.WindowTitle);

        // ---- Billing and numbering (Spec 12.5.12) ----
        Text("bill.purchasePrefix", "PINV-");
        Text("bill.salePrefix", "INV-");
        Number("bill.numberPadding", 4);
        Number("bill.nextPurchaseNo", 1);
        Number("bill.nextSaleNo", 1);
        Text("bill.provisionalPrefix", "PR-");
        Number("bill.nextProvisionalNo", 1);
        Text("bill.returnPrefix", "RET-");
        Number("bill.nextReturnNo", 1);
        Text("bill.quarantinePrefix", "Q-");
        Number("bill.nextQuarantineNo", 1);
        Text("bill.supplierReturnPrefix", "SR-");
        Number("bill.nextSupplierReturnNo", 1);
        Text("bill.stockTakePrefix", "ST-");
        Number("bill.nextStockTakeNo", 1);
        Text("bill.holdPrefix", "H-");
        Number("bill.nextHoldNo", 1);
        Text("bill.roundMode", "down10");
        Number("bill.roundTo", 10);

        // ---- Tax (Q-09 default off) ----
        Flag("tax.enabled", false);
        Number("tax.percent", 0);
        Text("tax.label", "Sales Tax");

        // ---- Discount (D-107: future profit default, owner-selectable retail, per-person caps) ----
        Flag("discount.enabled", true);
        // Retired keys retained for old databases/tools; active allowances live per person.
        Text("discount.mode", "retail"); // Retired legacy key, not the active basis.
        Text("discount.billBasis", "profit");
        Number("discount.maxPercentCashier", 5);
        Number("discount.maxPercentManager", 20);
        Flag("discount.blockBelowCost", true);

        // ---- Expiry and reorder ----
        Raw("expiry.levels",
            "[{\"level\":1,\"days\":365,\"color\":\"blue\",\"label\":\"Level 1 - 1 year\"}," +
            "{\"level\":2,\"days\":180,\"color\":\"yellow\",\"label\":\"Level 2 - 6 months\"}," +
            "{\"level\":3,\"days\":90,\"color\":\"red\",\"label\":\"Level 3 - 3 months\"}]");
        // Supplier returns (15.2.1, §9.3.6): goods go back only until the cutoff, and the board
        // starts reminding this many days before expiry.
        Number("supplier.returnCutoffDays", 90);
        Number("supplier.returnAlertDays", 180);

        Flag("reorder.enabled", true);

        // ---- Loyalty (off until the last phase) ----
        Flag("loyalty.enabled", false);
        Number("loyalty.rupeesPerPoint", 100);
        Number("loyalty.vipThreshold", 500);

        // ---- Receipt layout (the printer itself is declared once, at the top of this method) ----
        Text("receipt.datePosition", "top");
        Flag("receipt.showDiscount", true);

        // ---- Stock ----
        // Both legacy keys stay readable so an old database needs no destructive migration. D-93 removed
        // the checkbox and no production rule reads either key; historical alerts follow actual stock.
        Flag("stock.allowNegative", true);
        Flag("stock.warnNegative", true);

        // ---- Returns (U-28, D-02 and approved PR controls) ----
        Number("returns.maxDays", 0);
        Number("returns.prMaxPerReturnRupees", 5000);
        Number("returns.prDailyPerCashierRupees", 20000);
        Number("returns.prSameCustomerDays", 7);
        Number("refund.pendingDays", 30);

        // ---- Credit and account advances ----
        Flag("credit.blockOverLimit", true);
        Flag("credit.managerCanOverride", true);
        // Advances remain available by default, matching the established ledger behavior, but each
        // account type has its own owner-controlled switch and per-transaction cap.
        Flag("advance.customer.enabled", true);
        Number("advance.customer.maxRupees", 5000);
        Flag("advance.supplier.enabled", true);
        Number("advance.supplier.maxRupees", 5000);

        // ---- Online money (owner, points 5, 6, 8) ----
        // The reconciliation limit is stored in RUPEES (the same unit the owner speaks and the
        // screen shows), like every other limit in this file; the service converts to paisa at the
        // moment it compares. Cash and online are two separate limits on purpose: the owner ruled
        // that the two halves are counted separately, so a small online difference must never
        // borrow the cash limit and vice versa. Zero means "no settle at all for a non-owner" -
        // absence of a setting must never be the same as permission.
        Number("reconcile.cashLimit", 500);
        Number("reconcile.onlineLimit", 500);

        // ---- Security ----
        Number("security.pinLength", 4);
        Number("security.autoLockMinutes", 15);
        Number("security.sessionHours", 12);
        // The "forgot password" door (Phase 2, owner's word): empty means the factory word
        // ("area11") signs the owner in; otherwise this holds the hash of the owner's own word.
        // Locked out of the workbook - a hash must never travel in a spreadsheet.
        Text("security.recoveryWordHash", string.Empty);

        // ---- Backup (F-36) ----
        // On since v0.63.0 (owner's word, Nov 2026: data loss is the biggest fear). A new shop is
        // protected from its first day; an old shop is switched on by migration 032; the Backup
        // page keeps its one-tick switch for any shop that wants it off.
        Flag("backup.autoEnabled", true);
        Number("backup.everyHours", 24);
        Number("backup.keep", 7);
        // Bookkeeping for the daily backup: when it last ran and which file it made. Kept out of the
        // black box (written with SetUiOnly) - the backup itself writes its own audit line.
        Text("backup.lastRunAt", string.Empty);
        Text("backup.lastFile", string.Empty);
        // Recovery remains visible after the automatic restart that follows a restore.
        Text("backup.lastRestoreSummary", string.Empty);

        // ---- Cloud sync (manual is always available; Q4=C also permits configurable automatic sync) ----
        Flag("sync.enabled", false);
        Text("sync.url", string.Empty);
        Text("sync.key", string.Empty);
        Text("sync.table", "area11_sync");
        Text("sync.shopId", "shop-1");
        Text("sync.status", "not_configured");
        Text("sync.lastSyncAt", string.Empty);
        Text("sync.lastError", string.Empty);
        // Portion 15 is the separately approved Phase 7: the background timer is now allowed, and it
        // stays off until the owner ticks it. Minutes are validated (whole, 5 to 1440) on the save path.
        Flag("sync.automaticEnabled", false);
        Number("sync.automaticMinutes", 15);

        // ---- Master Phase 1 communication/reporting contracts (behavior in Phases 5 and 6) ----
        Flag("whatsapp.preparePdf", true);
        Text("whatsapp.exportDirectory", string.Empty);
        Flag("profit.showMargins", true);

        // ---- Session and the drawer (v0.35.0, D-92) ----
        // How long the counter may stand untouched before the person is signed out (hours; 0 = only
        // the 12-hour limit). Two hours by default: a cashier who bills all day never reaches it, one
        // who walks away with the drawer open does.
        Number("session.idleHours", 2);
        // The note a forgotten session leaves (SessionHandover writes it): empty means nothing is
        // pending, so an old database opens with nothing to complain about.
        Text("session.handoverAt", string.Empty);
        Text("session.handoverBy", string.Empty);

        // ---- Startup and close (Portion 16): manual starts and closes by hand; auto starts with
        // Windows; protected also asks for the password on every close. Manual by default: the
        // shop must opt into auto-start and protection on purpose.
        Text("startup.mode", "manual");

        // ---- Screen lockdown (owner's word, Nov 2026): off until the owner opts in; session.*
        // is the run's own silent telemetry (kill detection), never audited per write.
        Flag("lockdown.focusGuard", false);
        Flag("lockdown.fullscreen", false);
        Text("session.lastUser", string.Empty);
        Text("session.lastStart", string.Empty);
        Text("session.lastSeen", string.Empty);
        Flag("session.cleanExit", true);

        // ---- Application section labels (E-12/S-05) ----
        // One catalog supplies the defaults, the editor, the Core guard and the WPF resources.
        foreach (var label in AppLabelService.Definitions)
        {
            Text(label.SettingKey, label.DefaultText);
        }

        return map;
    }
}
