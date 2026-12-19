using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Login with a password (owner) or a PIN (staff), Spec 7.2.
/// • the secret is never logged — only "wrong secret" or "changed: yes/no";
/// • five failures lock that name for two minutes (in memory, like the reference);
/// • every attempt (success and failure) reaches the black box.
/// </summary>
public sealed class AuthService
{
    /// <summary>
    /// The factory recovery word (Phase 2, owner's word): "area11", the same word as the
    /// first-start owner password. While the owner never sets their own word, this word signs the
    /// owner in through the "forgot password" door. Spaces and case are forgiven ("Area 11" works).
    /// </summary>
    public const string FactoryRecoveryWord = "area11";

    public const string RecoveryWordKey = "security.recoveryWordHash";

    private const string RecoveryThrottleKey = "(recovery)";

    private const int MaxAttempts = 5;
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(2);
    private static readonly Dictionary<string, AttemptState> Attempts = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object AttemptGate = new();

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly SettingsService _settings;
    private readonly LogService _log;

    public AuthService(Database db, AuditService audit, SettingsService settings, LogService log)
    {
        _db = db;
        _audit = audit;
        _settings = settings;
        _log = log;
    }

    public ServiceResult<User> Login(string? name, string secret) =>
        VerifyCore(name, secret, touchLogin: true, failedAction: "login_failed", okAction: "login",
            systemError: "Sign-in is not possible right now. Please try again.");

    /// <summary>
    /// Portion 16: proves a name + password/PIN without signing in, for the protected-close prompt.
    /// The same throttle, hashes and sentences as <see cref="Login"/> - guessing at the × is slowed
    /// exactly like guessing at sign-in - but it touches no last_login and audits as an unlock, so
    /// proving who may close never looks like a sign-in in the black box.
    /// </summary>
    public ServiceResult<User> VerifySecret(string? name, string secret) =>
        VerifyCore(name, secret, touchLogin: false, failedAction: "unlock_failed", okAction: "unlock",
            systemError: "The password could not be checked right now. Please try again.");

    /// <summary>
    /// Roman point 1 (owner, 2026-12-03): the person TAKING the drawer proves it is really him.
    ///
    /// Why a separate door and not <see cref="VerifySecret"/>: this proof must move nothing. It must
    /// not touch last_login, must not mint a session lease (a lease would let the receiver's name be
    /// used elsewhere without a real sign-in), and it must be recorded as a drawer answer, not as an
    /// unlock. What it DOES share with the sign-in and the close prompt is the same throttle: five
    /// wrong answers lock that name for two minutes, and every attempt is in the black box.
    ///
    /// The caller passes the chosen receiver's **account id**, never a name: a rename or two people
    /// with the same name must not be able to move one person's proof onto another person's drawer.
    /// This door answers exactly one question - "does this secret belong to that account" - and
    /// nothing else.
    /// </summary>
    public ServiceResult<HandoverProof> VerifyHandoverReceiver(int userId, string secret) =>
        VerifyHandoverCore(userId, secret);

    /// <summary>
    /// The same answer as the sign-in path, plus the exact hashes that were proved. The caller
    /// (ShiftService) keeps that stamp and re-reads the row inside its own money transaction: a
    /// password changed between the two reads refuses the handover, so one person's proof can never
    /// end up on another person's drawer.
    /// </summary>
    /// <summary>
    /// Roman point 1, the door's own question asked on its own: how many seconds a receiver is
    /// still locked out for. Zero means open. ShiftService asks this BEFORE it enters a password,
    /// because a locked door is not an answer to the offer - the five wrong answers are already
    /// five witness rows, and a sixth "wait two minutes" row would say somebody was asked again
    /// when nobody was.
    /// </summary>
    public int HandoverLockSeconds(int userId)
    {
        if (userId <= 0)
        {
            return 0;
        }

        return IsLocked(ThrottleKey(userId), out var remaining)
            ? (int)Math.Ceiling(remaining.TotalSeconds)
            : 0;
    }

    private ServiceResult<HandoverProof> VerifyHandoverCore(int userId, string secret)
    {
        if (userId <= 0)
        {
            return ServiceResult<HandoverProof>.Fail("Choose the person who is taking the drawer.");
        }

        if (string.IsNullOrEmpty(secret))
        {
            return ServiceResult<HandoverProof>.Fail("Enter the password or PIN.");
        }

        // The throttle key is the drawer's own shop plus the account's CURRENT stored name. The shop
        // half matters: the attempt table is an in-memory static, and the Windows run proved what a
        // name-only key does across databases - three tests whose cashier is called Bilal shared one
        // lock, so a stranger's five wrong answers locked the sixth. Two shops (or the live file and
        // a restored copy) must never lock each other.
        var throttleKey = ThrottleKey(userId);

        if (IsLocked(throttleKey, out var remaining))
        {
            return ServiceResult<HandoverProof>.Fail(
                $"Too many attempts. Try again in {Math.Ceiling(remaining.TotalSeconds)} seconds.");
        }

        try
        {
            using var connection = _db.Open();

            // By ID, never by name: a rename, or two people with the same name, must never put one
            // person's proof on another person's drawer.
            var user = _db.QuerySingle<User>(connection,
                "SELECT id, name, role, active FROM users WHERE id = @id LIMIT 1;", new { id = userId });

            if (user is not { Active: true })
            {
                RegisterFailure(throttleKey);
                return ServiceResult<HandoverProof>.Fail("No such user, or the account is switched off.");
            }

            var secrets = _db.QuerySingle<SecretRow>(connection,
                "SELECT password_hash, pin_hash FROM users WHERE id = @id;", new { id = user.Id });

            var valid = PasswordHasher.Verify(secret, secrets?.PasswordHash)
                        || PasswordHasher.Verify(secret, secrets?.PinHash);

            if (!valid)
            {
                RegisterFailure(throttleKey);

                // No audit row here: a wrong secret is a REFUSAL, and ShiftService writes refusals
                // together with the witness row in one transaction, so the black box and the answer
                // table can never disagree about whether Bilal was asked.
                return ServiceResult<HandoverProof>.Fail("The password or PIN is not correct.");
            }

            ClearFailures(throttleKey);

            // Nothing is written here at all - no audit row, no session lease, no last_login. A
            // proof is a question asked of the stored hashes, and it happens BEFORE the money
            // transaction: if it wrote a row and the handover then failed (a broken trigger, a
            // refusal), the shop would be left with an "accepted" line for a drawer that never
            // moved. The successful path writes its own line inside the transaction.

            // No session lease and no last_login: a drawer acceptance is a proof, not a sign-in.
            return ServiceResult<HandoverProof>.Success(new HandoverProof
            {
                User = user,
                Stamp = SecretStamp(secrets?.PasswordHash, secrets?.PinHash)
            });
        }
        catch (Exception exception)
        {
            _log.Error("A drawer handover password could not be checked.", exception);
            return ServiceResult<HandoverProof>.Fail(
                "The password could not be checked right now. Please try again.");
        }
    }

    /// <summary>The stored name of an account, for the throttle key only - never for identity.</summary>
    private string ThrottleKey(int userId)
    {
        var shop = _db.FilePath ?? string.Empty;

        try
        {
            using var connection = _db.Open();
            var name = _db.Scalar(connection, "SELECT name FROM users WHERE id = @id;", new { id = userId });
            var text = (name?.ToString() ?? string.Empty).Trim();
            return text.Length == 0
                ? shop + "|user " + userId.ToString(CultureInfo.InvariantCulture)
                : shop + "|" + text;
        }
        catch (Exception)
        {
            return shop + "|user " + userId.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// One stable fingerprint of the two stored hashes. Two reads agree only when **both** hashes
    /// are byte-identical, so a password reset, a PIN reset or either one being cleared all change
    /// it - which is exactly what "the account changed under us" means.
    /// </summary>
    internal static string SecretStamp(string? passwordHash, string? pinHash) =>
        System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes((passwordHash?.Length ?? 0) + ":" + passwordHash + ":" + pinHash)));

    private ServiceResult<User> VerifyCore(
        string? name, string secret, bool touchLogin, string failedAction, string okAction, string systemError)
    {
        var cleanName = (name ?? string.Empty).Trim();

        if (string.IsNullOrEmpty(secret))
        {
            return ServiceResult<User>.Fail("Enter the password or PIN.");
        }

        var throttleKey = cleanName.Length == 0 ? "(owner)" : cleanName;

        if (IsLocked(throttleKey, out var remaining))
        {
            return ServiceResult<User>.Fail(
                $"Too many attempts. Try again in {Math.Ceiling(remaining.TotalSeconds)} seconds.");
        }

        try
        {
            using var connection = _db.Open();

            var user = cleanName.Length == 0
                ? _db.QuerySingle<User>(connection,
                    "SELECT id, name, role, active FROM users WHERE role = 'owner' AND active = 1 ORDER BY id LIMIT 1;")
                : _db.QuerySingle<User>(connection,
                    "SELECT id, name, role, active FROM users WHERE lower(name) = lower(@name) AND active = 1 LIMIT 1;",
                    new { name = cleanName });

            if (user is null)
            {
                RegisterFailure(throttleKey);
                _audit.Record(connection, null, "Auth", failedAction, "users", null,
                    details: cleanName.Length == 0 ? "no owner account" : $"unknown user '{cleanName}'");
                return ServiceResult<User>.Fail("No such user, or the account is switched off.");
            }

            var secrets = _db.QuerySingle<SecretRow>(connection,
                "SELECT password_hash, pin_hash FROM users WHERE id = @id;",
                new { id = user.Id });

            var valid = PasswordHasher.Verify(secret, secrets?.PasswordHash)
                        || PasswordHasher.Verify(secret, secrets?.PinHash);

            if (!valid)
            {
                RegisterFailure(throttleKey);
                _audit.Record(connection, user, "Auth", failedAction, "users", user.Id.ToString(),
                    details: "wrong password/PIN");
                return ServiceResult<User>.Fail("The password or PIN is not correct.");
            }

            ClearFailures(throttleKey);

            if (touchLogin)
            {
                _db.Execute(connection, "UPDATE users SET last_login_at = @at WHERE id = @id;",
                    new { at = Clock.Now(), id = user.Id });
            }

            _audit.Record(connection, user, "Auth", okAction, "users", user.Id.ToString());

            _db.Sessions.Issue(user, secrets?.PasswordHash, secrets?.PinHash, closeOnly: !touchLogin);
            return ServiceResult<User>.Success(user);
        }
        catch (Exception exception)
        {
            _log.Error("Login failed because of a system error.", exception);
            return ServiceResult<User>.Fail(systemError);
        }
    }

    /// <summary>Interactive authentication only;VerifySecret's close-only proof cannot sign in.</summary>
    public ServiceResult CheckSession(User? user)
    {
        try
        {
            if (!_db.Sessions.Enabled) return ServiceResult.Fail("Authenticated sessions are not enabled.");
            _db.Sessions.Require(user);
            return ServiceResult.Success();
        }
        catch (Exception) { return ServiceResult.Fail("The authenticated session ended or could not be verified. Sign in again."); }
    }

    public void Logout(User? user)
    {
        _db.Sessions.Revoke(user); // Revoke even if opening/auditing subsequently fails.
        try
        {
            using var connection = _db.Open();
            _audit.Record(connection, user, "Auth", "logout", "users", user?.Id.ToString());
        }
        catch (Exception exception)
        {
            _log.Warn($"Logout could not be audited: {exception.Message}");
        }
    }

    /// <summary>Full administrative roster: current active Owner only, never a sign-in directory.</summary>
    public ServiceResult<List<User>> ListUsers(User? actor)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                RequireStaffReader(connection, actor);
                var users = _db.Query<User>(connection,
                    "SELECT id, name, role, active FROM users ORDER BY CASE role WHEN 'owner' THEN 0 WHEN 'manager' THEN 1 ELSE 2 END, name COLLATE NOCASE;");
                foreach (var person in users)
                    person.StaffForm = new StaffEditForm(person, EditConcurrency.Capture(_db, connection, "staff", person.Id));
                return ServiceResult<List<User>>.Success(users);
            });
        }
        catch (ValidationException exception) { return ServiceResult<List<User>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The staff list could not be loaded.", exception);
            return ServiceResult<List<User>>.Fail("The staff list could not be loaded.");
        }
    }

    /// <summary>Small active-person picker for existing Cash handover, not staff administration.</summary>
    public ServiceResult<List<User>> ListHandoverPeople(User? actor)
    {
        try
        {
            using var connection = _db.Open();
            var permissions = new PermissionService(_db, _log, _audit);
            var reader = SnapshotReadAccess.Require(_db, connection, permissions, actor, Modules.Cash);
            var users = _db.Query<User>(connection,
                "SELECT id, name, role, active FROM users WHERE active = 1 AND id <> @id ORDER BY CASE role WHEN 'owner' THEN 0 WHEN 'manager' THEN 1 ELSE 2 END, name COLLATE NOCASE;",
                new { id = reader.Id });
            return ServiceResult<List<User>>.Success(users);
        }
        catch (ValidationException exception) { return ServiceResult<List<User>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The handover people could not be read.", exception);
            return ServiceResult<List<User>>.Fail("The handover people could not be read. Refresh or sign in again.");
        }
    }

    /// <summary>No roster data; UI check, not a reusable authorization token.</summary>
    public ServiceResult CheckStaffAccess(User? actor)
    {
        try
        {
            using var connection = _db.Open();
            RequireStaffReader(connection, actor);
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception) { return ServiceResult.Fail("Current owner access could not be confirmed."); }
    }

    private User RequireStaffReader(SqliteConnection connection, User? actor)
    {
        if (actor is not { Active: true, IsOwner: true } || actor.Id <= 0)
            throw new ValidationException("Only the active owner can read staff administration.");
        return OwnerAccess.Require(_db, connection, actor);
    }

    /// <summary>Owner creates staff (Spec 7.1.2). Staff sign in with a PIN.</summary>
    public ServiceResult<int> CreateStaff(User actor, string name, UserRole role, string pin)
    {
        var outcome = new TransactionOutcome();
        try
        {
            if (!actor.IsOwner)
                return new ServiceResult<int> { Error = "Only the owner can create staff accounts.", NoCommitConfirmed = true };
            var cleanName = (name ?? string.Empty).Trim();
            if (cleanName.Length < 2)
                return new ServiceResult<int> { Error = "Enter the person's name.", NoCommitConfirmed = true };
            var cleanPin = (pin ?? string.Empty).Trim();
            var saved = _db.Tx(connection =>
            {
                var owner = OwnerAccess.Require(_db, connection, actor);
                // Same configured length/fallback rule,read under the write lock,not a stale app cache.
                var rawLength = _db.QuerySingle<string>(connection,
                    "SELECT value FROM settings WHERE key='security.pinLength';");
                var pinLength = int.TryParse(rawLength, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out var length) ? length : 4;
                if (cleanPin.Length != pinLength || !cleanPin.All(char.IsDigit))
                    throw new ValidationException($"The PIN must be exactly {pinLength} digits.");
                var duplicate = Convert.ToInt64(_db.Scalar(connection,
                    "SELECT COUNT(1) FROM users WHERE lower(name) = lower(@name);", new { name = cleanName }) ?? 0L);

                if (duplicate > 0)
                    throw new ValidationException("A person with this name already exists.");
                _db.Execute(connection,
                    "INSERT INTO users(name, role, pin_hash, active, created_at) VALUES(@name, @role, @pin, 1, @at);",
                    new
                    {
                        name = cleanName,
                        role = UserRoles.ToDb(role),
                        pin = PasswordHasher.Hash(cleanPin),
                        at = Clock.Now()
                    });
                var newId = (int)_db.NextId(connection);
                _audit.Record(connection, owner, "Users", "create", "users", newId.ToString(),
                    newValue: $"{{\"name\":\"{cleanName}\",\"role\":\"{UserRoles.ToDb(role)}\",\"pin\":\"set\"}}");
                return CaptureStaffEdit(connection, newId);
            }, outcome);
            return new ServiceResult<int> { Ok = true, Value = saved.Id, StaffEdit = saved, EditVersion = saved.StaffForm!.EditVersion };
        }
        catch (ValidationException exception)
        {
            return CreateStaffFailure(outcome, exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("A staff account could not be created.", exception);
            return CreateStaffFailure(outcome, "The staff account was not saved; no commit was made.");
        }
    }

    private static ServiceResult<int> CreateStaffFailure(TransactionOutcome outcome, string noCommitError) =>
        new() { Error = outcome.NoCommitConfirmed ? noCommitError
            : "Staff account creation is unconfirmed. Verify the staff list before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };

    /// <summary>Owner resets a password or PIN. The black box only records that it changed.</summary>
    public ServiceResult SetSecret(User actor, int userId, string newSecret, bool isPassword) =>
        SetSecretCore(actor, userId, newSecret, isPassword, null, checkedEdit: false);

    public ServiceResult SetSecret(User actor, int userId, string newSecret, bool isPassword, EditVersion? expected) =>
        SetSecretCore(actor, userId, newSecret, isPassword, expected, checkedEdit: true);

    private ServiceResult SetSecretCore(User actor, int userId, string newSecret, bool isPassword, EditVersion? expected, bool checkedEdit)
    {
        if (!actor.IsOwner)
        {
            return new ServiceResult { Error = "Only the owner can change passwords and PINs.", NoCommitConfirmed = true };
        }

        if (newSecret.Trim().Length < (isPassword ? 4 : 3))
        {
            return new ServiceResult { Error = isPassword ? "The password is too short." : "The PIN is too short.", NoCommitConfirmed = true };
        }

        var outcome = new TransactionOutcome();
        try
        {
            return _db.Tx(connection =>
            {
                var owner = OwnerAccess.Require(_db, connection, actor);
                var target = _db.QuerySingle<User>(connection,
                    "SELECT id, name, role, active FROM users WHERE id = @id;", new { id = userId });
                if (target is null) throw new ValidationException("That person no longer exists.");
                if (checkedEdit)
                {
                    RequireStaffEdit(connection, userId, expected);
                    if (isPassword != target.IsOwner)
                        throw new ValidationException("The credential type changed or does not match this account. Refresh and review.");
                }
                var column = isPassword ? "password_hash" : "pin_hash";
                var otherColumn = isPassword ? "pin_hash" : "password_hash";

                _db.Execute(connection, $"UPDATE users SET {column} = @hash, {otherColumn} = NULL WHERE id = @id;",
                    new { hash = PasswordHasher.Hash(newSecret.Trim()), id = userId });

                _audit.Record(connection, owner, "Users", "secret_change", "users", userId.ToString(),
                    oldValue: "{\"secret\":\"set\"}", newValue: "{\"secret\":\"changed\"}");
                var saved = CaptureStaffEdit(connection, userId);
                return new ServiceResult { Ok = true, EditVersion = saved.StaffForm!.EditVersion, StaffEdit = saved };
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return StaffFailure(outcome, exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error($"The secret of user {userId} could not be changed.", exception);
            return StaffFailure(outcome, "The credential was not saved; no commit was made.");
        }
    }

    /// <summary>
    /// The "forgot password" door (Phase 2, owner's word): the recovery word signs the owner in,
    /// with the same throttle as the sign-in so guessing is slowed exactly the same way. The black
    /// box records the recovery - and whether the factory word or the owner's own word opened it.
    /// </summary>
    public ServiceResult<User> RecoverOwner(string? word)
    {
        var clean = NormalizeWord(word);

        if (clean.Length == 0)
        {
            return ServiceResult<User>.Fail("Enter the recovery word.");
        }

        if (IsLocked(RecoveryThrottleKey, out var remaining))
        {
            return ServiceResult<User>.Fail(
                $"Too many attempts. Try again in {Math.Ceiling(remaining.TotalSeconds)} seconds.");
        }

        try
        {
            using var connection = _db.Open();

            var user = _db.QuerySingle<User>(connection,
                "SELECT id, name, role, active FROM users WHERE role = 'owner' AND active = 1 ORDER BY id LIMIT 1;");

            if (user is null)
            {
                RegisterFailure(RecoveryThrottleKey);
                _audit.Record(connection, null, "Auth", "owner_recover_failed", "users", null,
                    details: "no owner account");
                return ServiceResult<User>.Fail("No owner account exists.");
            }

            var stored = ReadRecoveryHash();
            var factory = stored.Trim().Length == 0;
            var valid = factory
                ? clean == FactoryRecoveryWord
                : PasswordHasher.Verify(clean, stored);

            if (!valid)
            {
                RegisterFailure(RecoveryThrottleKey);
                _audit.Record(connection, user, "Auth", "owner_recover_failed", "users", user.Id.ToString(),
                    details: "wrong recovery word");
                return ServiceResult<User>.Fail("The recovery word is not correct.");
            }

            ClearFailures(RecoveryThrottleKey);

            _db.Execute(connection, "UPDATE users SET last_login_at = @at WHERE id = @id;",
                new { at = Clock.Now(), id = user.Id });

            _audit.Record(connection, user, "Auth", "owner_recovered", "users", user.Id.ToString(),
                details: factory ? "factory word" : "own word");

            if (!string.Equals(stored, ReadRecoveryHash(), StringComparison.Ordinal))
                throw new ValidationException("The recovery word changed. Try again.");
            _db.Sessions.IssueRecoveredOwner(user);
            return ServiceResult<User>.Success(user);
        }
        catch (Exception exception)
        {
            _log.Error("Owner recovery failed because of a system error.", exception);
            return ServiceResult<User>.Fail("Sign-in is not possible right now. Please try again.");
        }
    }

    private string ReadRecoveryHash() => _db.Read(connection =>
    {
        var raw = _db.QuerySingle<string>(connection,
            "SELECT value FROM settings WHERE key = @key;", new { key = RecoveryWordKey });
        return raw is null ? string.Empty : System.Text.Json.JsonSerializer.Deserialize<string>(raw) ?? string.Empty;
    });

    /// <summary>Authorized local recovery baseline;neither the word nor its hash is exposed.</summary>
    public ServiceResult<RecoveryEditForm> LoadRecoveryEditForm(User? actor) => _settings.LoadRecoveryEditForm(actor);

    /// <summary>
    /// The owner sets their own recovery word - or an empty word, which hands the door back to the
    /// factory word so the escape hatch can never be left without one. Only the hash is stored, and
    /// the black box records that it changed, never the word or its hash.
    /// </summary>
    public ServiceResult SetRecoveryWord(User actor, string? word) =>
        SetRecoveryWordCore(actor, word, null, checkedEdit: false);

    public ServiceResult SetRecoveryWord(User actor, string? word, EditVersion? expected) =>
        SetRecoveryWordCore(actor, word, expected, checkedEdit: true);

    private ServiceResult SetRecoveryWordCore(User actor, string? word, EditVersion? expected, bool checkedEdit)
    {
        if (!actor.IsOwner)
        {
            return new ServiceResult { Error = "Only the owner can change the recovery word.", NoCommitConfirmed = true };
        }

        var clean = NormalizeWord(word);

        if (clean.Length > 0 && (clean.Length < 4 || clean.Length > 40))
        {
            return new ServiceResult { Error = "The recovery word must be 4 to 40 letters.", NoCommitConfirmed = true };
        }

        try
        {
            var stored = clean.Length == 0 ? string.Empty : PasswordHasher.Hash(clean);

            // Save the hash quietly, but verify the live owner and record a non-secret event
            // in the SAME transaction. The generic settings paths refuse this key.
            return checkedEdit ? _settings.SaveRecoveryHash(actor, stored, expected)
                : _settings.SaveRecoveryHash(actor, stored);
        }
        catch (Exception exception)
        {
            _log.Error("The recovery word could not be changed.", exception);
            // A delegated call that throws has no reliable outcome receipt.
            return new ServiceResult { Error = "Recovery word saving is unconfirmed. Refresh and verify before retrying." };
        }
    }

    /// <summary>" Area 11 " and "area11" open the same door: trimmed, lowercased, spaceless.</summary>
    public static string NormalizeWord(string? word) =>
        (word ?? string.Empty).Trim().ToLowerInvariant().Replace(" ", string.Empty);

    public ServiceResult SetActive(User actor, int userId, bool active) =>
        SetActiveCore(actor, userId, active, null, checkedEdit: false);

    public ServiceResult SetActive(User actor, int userId, bool active, EditVersion? expected) =>
        SetActiveCore(actor, userId, active, expected, checkedEdit: true);

    private ServiceResult SetActiveCore(User actor, int userId, bool active, EditVersion? expected, bool checkedEdit)
    {
        if (!actor.IsOwner)
        {
            return new ServiceResult { Error = "Only the owner can switch an account on or off.", NoCommitConfirmed = true };
        }

        var outcome = new TransactionOutcome();
        try
        {
            return _db.Tx(connection =>
            {
                var owner = OwnerAccess.Require(_db, connection, actor);
                var target = _db.QuerySingle<User>(connection,
                    "SELECT id, name, role, active FROM users WHERE id = @id;", new { id = userId });
                if (target is null) throw new ValidationException("That person no longer exists.");
                if (target.IsOwner && !active)
                    throw new ValidationException("The owner account cannot be switched off.");
                if (checkedEdit) RequireStaffEdit(connection, userId, expected);
                _db.Execute(connection, "UPDATE users SET active = @active WHERE id = @id;",
                    new { active = active ? 1 : 0, id = userId });

                _audit.Record(connection, owner, "Users", active ? "activate" : "deactivate", "users",
                    userId.ToString());
                var saved = CaptureStaffEdit(connection, userId);
                return new ServiceResult { Ok = true, EditVersion = saved.StaffForm!.EditVersion, StaffEdit = saved };
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return StaffFailure(outcome, exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error($"User {userId} could not be switched.", exception);
            return StaffFailure(outcome, "The account status was not saved; no commit was made.");
        }
    }

    private void RequireStaffEdit(SqliteConnection connection, int userId, EditVersion? expected)
    {
        if (expected is null) throw new ValidationException("The staff editor changed or was not loaded. Refresh and review before saving.");
        EditConcurrency.Require(_db, connection, "staff", userId, expected);
    }

    private User CaptureStaffEdit(SqliteConnection connection, int userId)
    {
        var saved = _db.QuerySingle<User>(connection,
            "SELECT id, name, role, active FROM users WHERE id = @id;", new { id = userId })
            ?? throw new ValidationException("That person no longer exists.");
        saved.StaffForm = new StaffEditForm(saved, EditConcurrency.Capture(_db, connection, "staff", userId));
        return saved; // Public metadata only,no hashes and no session proof issued/carried.
    }

    private static ServiceResult StaffFailure(TransactionOutcome outcome, string noCommitError) =>
        new() { Error = outcome.NoCommitConfirmed ? noCommitError
            : "Staff account saving is unconfirmed. Refresh and verify before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };

    private static void RegisterFailure(string key)
    {
        lock (AttemptGate)
        {
            if (!Attempts.TryGetValue(key, out var state))
            {
                state = new AttemptState();
                Attempts[key] = state;
            }

            state.Count++;

            if (state.Count >= MaxAttempts)
            {
                state.LockedUntil = DateTime.UtcNow + LockDuration;
                state.Count = 0;
            }
        }
    }

    private static bool IsLocked(string key, out TimeSpan remaining)
    {
        lock (AttemptGate)
        {
            remaining = TimeSpan.Zero;

            if (!Attempts.TryGetValue(key, out var state) || state.LockedUntil <= DateTime.UtcNow)
            {
                return false;
            }

            remaining = state.LockedUntil - DateTime.UtcNow;
            return true;
        }
    }

    /// <summary>
    /// Tests only: forget one name's failures so a two-minute wait does not have to be slept through.
    /// Never called by the application, and it cannot unlock a real user in a real shop because the
    /// throttle lives in memory of one process.
    /// </summary>
    internal static void ResetThrottleForTests(string name, string? shop = null) =>
        ClearFailures((shop ?? string.Empty) + "|" + (name ?? string.Empty).Trim());

    private static void ClearFailures(string key)
    {
        lock (AttemptGate)
        {
            Attempts.Remove(key);
        }
    }

    private sealed class AttemptState
    {
        public int Count { get; set; }

        public DateTime LockedUntil { get; set; }
    }

    private sealed class SecretRow
    {
        public string? PasswordHash { get; set; }

        public string? PinHash { get; set; }
    }
}

/// <summary>
/// A proven drawer receiver (Roman point 1). Deliberately **not** a login session: it carries the
/// person and a fingerprint of the exact stored hashes, and nothing here can open a business page,
/// mint a lease or change who is signed in. ShiftService compares the fingerprint inside its own
/// money transaction and refuses when the account moved underneath.
/// </summary>
public sealed class HandoverProof
{
    public User User { get; init; } = new();

    /// <summary>SHA-256 over both stored hashes; equal reads mean the same secret is still on file.</summary>
    public string Stamp { get; init; } = string.Empty;
}
