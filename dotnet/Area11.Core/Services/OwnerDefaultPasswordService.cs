using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>
/// Portion 2 (owner's word, Nov 2026): until the factory owner password is changed, no business
/// screen may open - for anyone, because the known word `area11` guards the owner seat and every
/// shop secret behind it.
///
/// The rule lives here in Core so the window that asks and the tests that prove it agree on the
/// same answers:
///
///   • the change is refused unless the actor is the **active owner** (no staff member may rotate
///     the owner's word);
///   • both entries must match, the secret must be at least 4 characters (the same floor the
///     staff-secret editor uses), and it must not be the factory word itself;
///   • the write goes through the normal audited `SetSecret` path - the black box records
///     `secret_change`, never the password;
///   • after a reported success the factory check is **re-run against the database** - if the
///     owner's hash somehow still verifies against `area11`, this returns a failure and business
///     screens stay closed. A change that did not take is never treated as done.
///
/// Anything else the owner does - sessions, roles, permissions, recovery words - is out of scope
/// here on purpose.
/// </summary>
public sealed class OwnerDefaultPasswordService
{
    /// <summary>The word printed on the sign-in screen at first start. It is public knowledge; that is the problem.</summary>
    public const string FactoryWord = "area11";

    private const int MinimumLength = 4;

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly SettingsService _settings;
    private readonly LogService _log;
    private readonly SeedService _seed;

    public OwnerDefaultPasswordService(Database db, AuditService audit, SettingsService settings, LogService log)
    {
        _db = db;
        _audit = audit;
        _settings = settings;
        _log = log;
        _seed = new SeedService(db, log);
    }

    /// <summary>True while the first-owner password verifies against the factory word.</summary>
    public bool IsFactoryDefault() => _seed.UsesDefaultOwnerPassword();

    /// <summary>
    /// The one legitimate way to leave the first-start state: the active owner sets a new password.
    /// On failure nothing is written and the error sentence says exactly why.
    /// </summary>
    public ServiceResult ChangeOwnFactoryPassword(User? actor, string? newPassword, string? confirm)
    {
        if (actor is not { Active: true, IsOwner: true } || actor.Id <= 0)
        {
            return ServiceResult.Fail("Only the active owner can change the admin password.");
        }

        var trimmedNew = (newPassword ?? string.Empty).Trim();
        var trimmedConfirm = (confirm ?? string.Empty).Trim();

        if (trimmedNew.Length < MinimumLength)
        {
            return ServiceResult.Fail($"The password is too short. Use at least {MinimumLength} characters.");
        }

        if (!string.Equals(trimmedNew, trimmedConfirm, StringComparison.Ordinal))
        {
            return ServiceResult.Fail("The two entries do not match.");
        }

        if (string.Equals(trimmedNew, FactoryWord, StringComparison.Ordinal))
        {
            return ServiceResult.Fail("The new password must not be the factory password. Choose another word.");
        }

        var auth = new AuthService(_db, _audit, _settings, _log);
        var written = auth.SetSecret(actor, actor.Id, trimmedNew, isPassword: true);
        if (!written.Ok)
        {
            return ServiceResult.Fail(written.Error ?? "The password was not saved. No change was made.");
        }

        // Backstop: a reported success is not a changed password until the database says so.
        if (_seed.UsesDefaultOwnerPassword())
        {
            _log.Warn("The change was reported saved but the factory check still matches; business stays closed.");
            return ServiceResult.Fail("The password is still the factory password. Business stays closed - choose a different word.");
        }

        _log.Info("The owner changed the factory admin password; business screens may open.");
        return ServiceResult.Success();
    }
}
