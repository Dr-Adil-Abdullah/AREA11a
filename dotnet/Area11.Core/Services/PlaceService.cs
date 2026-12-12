using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Dapper;

namespace Area11.Core.Services;

/// <summary>
/// The shared place list (owner's point D, 2026-12-03): the towns and areas a customer or a supplier
/// is written against.
///
/// The owner asked for two things that pull in opposite directions - "choose from a list, do not type
/// freely" and "I must be able to add a name on the spot" - so this service does both and keeps ONE
/// rule for the pair: a name that already exists is **reused** (the id of the existing row is
/// returned), never duplicated with a different spelling. That is exactly the owner's answer for the
/// supplier place: «پرانا نام منتخب» - pick the old name, the supplier is new.
///
/// **Counting users:** only customers carry a place so far (migration 044). A supplier's city arrives
/// with its own migration (point F) and joins the same two counts below - the sentences already say
/// "record", not "customer", so they will stay true without a rewrite.
///
/// Nothing is deleted. `SetActive(false)` puts a name away; every record that points at it keeps
/// showing its name with "put away" beside it, because deleting would leave those records blank.
/// </summary>
public sealed class PlaceService
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly LogService _log;

    public PlaceService(Database db, AuditService audit, LogService log)
    {
        _db = db;
        _audit = audit;
        _log = log;
    }

    /// <summary>
    /// Every live name for one list, alphabetically. A name typed as 'any' is offered to both lists -
    /// that is how a shop that never uses the two lists separately still works.
    /// </summary>
    public ServiceResult<List<Place>> List(string? kind)
    {
        var clean = PlaceKind.Clean(kind);
        try
        {
            using var connection = _db.Open();
            var rows = _db.Query<Place>(connection, @"
SELECT p.id AS id, p.name AS name, p.type AS type, p.external_id AS externalId, IFNULL(p.active, 1) AS active,
       (SELECT COUNT(1) FROM customers c WHERE c.place_id = p.id AND c.active = 1)
       + (SELECT COUNT(1) FROM suppliers s WHERE s.place_id = p.id AND s.active = 1) AS inUse
FROM places p
WHERE IFNULL(p.active, 1) = 1
  AND (@kind = 'any' OR p.type = @kind OR p.type = 'any')
ORDER BY p.name COLLATE NOCASE;",
                new { kind = clean }).ToList();

            return ServiceResult<List<Place>>.Success(rows);
        }
        catch (Exception exception)
        {
            _log.Error("The place list could not be read.", exception);
            return ServiceResult<List<Place>>.Fail("The place list could not be read.");
        }
    }

    /// <summary>
    /// Finds a name or adds it, and returns its id - the single door both forms use.
    ///
    /// The three promises:
    ///   • **an existing name is reused.** "lahore" and "Lahore" are one place, not two, because the
    ///     comparison is case-insensitive and ignores extra spaces. This is what stops one town
    ///     from being split across two spellings;
    ///   • **a put-away name is brought back**, not duplicated - the same row, so every record that
    ///     already shows it keeps working;
    ///   • **a name used by the other list is offered to this one too** (type becomes 'any') rather
    ///     than existing twice with two ids. The owner's "pick the old name" works in both lists.
    /// </summary>
    public ServiceResult<Place> Ensure(User? actor, string? kind, string? name)
    {
        var type = PlaceKind.Clean(kind);
        var clean = CleanName(name);
        if (clean.Length < 2)
        {
            return ServiceResult<Place>.Fail("Type the name of the place first (at least two letters).");
        }

        if (clean.Length > 60)
        {
            return ServiceResult<Place>.Fail("That place name is too long. Keep it under sixty letters.");
        }

        var outcome = new TransactionOutcome();
        try
        {
            var id = _db.Tx(connection =>
            {
                var existing = _db.QuerySingle<Place>(connection, @"
SELECT p.id AS id, p.name AS name, p.type AS type, p.external_id AS externalId, IFNULL(p.active, 1) AS active
FROM places p
WHERE p.name = @name COLLATE NOCASE
ORDER BY IFNULL(p.active, 1) DESC, p.id
LIMIT 1;", new { name = clean });

                if (existing is not null)
                {
                    // The row is reused. Two things may still need writing: it was put away, or it
                    // belongs to the other list only.
                    var reactivate = !existing.Active;
                    var widen = existing.Type != PlaceKind.Any && existing.Type != type;
                    if (reactivate || widen)
                    {
                        _db.Execute(connection, @"
UPDATE places SET active = 1, type = @type WHERE id = @id;",
                            new { type = widen ? PlaceKind.Any : existing.Type, id = existing.Id });
                        _audit.Record(connection, actor, "Places", reactivate ? "reactivate" : "widen", "places",
                            existing.Id.ToString(), newValue: clean);
                    }

                    existing.Active = true;
                    if (widen) existing.Type = PlaceKind.Any;
                    return existing.Id;
                }

                var externalId = Guid.NewGuid().ToString("N");
                _db.Execute(connection, @"
INSERT INTO places(name, type, external_id, active, created_at) VALUES(@name, @type, @externalId, 1, @at);",
                    new { name = clean, type, externalId, at = Clock.Now() });
                var newId = (int)_db.NextId(connection);
                _audit.Record(connection, actor, "Places", "create", "places", newId.ToString(),
                    newValue: clean);
                return newId;
            }, outcome);

            using var connection = _db.Open();
            var saved = _db.QuerySingle<Place>(connection, @"
SELECT id, name, type, external_id AS externalId, IFNULL(active, 1) AS active
FROM places WHERE id = @id;", new { id });
            return saved is null
                ? ServiceResult<Place>.Fail("The place was saved but could not be read back.")
                : ServiceResult<Place>.Success(saved);
        }
        catch (Exception exception)
        {
            _log.Error("A place could not be saved.", exception);
            return new ServiceResult<Place>
            {
                Error = outcome.NoCommitConfirmed
                    ? "The place was not saved. Nothing was written."
                    : "The place save outcome is unconfirmed. Reopen the list before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed
            };
        }
    }

    /// <summary>
    /// Puts a name away. Refused while live records still point at it, and the refusal says how many -
    /// a shop that puts away "Lahore" while four suppliers are written against it would see four
    /// forms it cannot read. Never deletes a row.
    /// </summary>
    public ServiceResult<int> SetActive(User? actor, int id, bool active)
    {
        if (id <= 0)
        {
            return ServiceResult<int>.Fail("Choose a place first.");
        }

        var outcome = new TransactionOutcome();
        try
        {
            _db.Tx(connection =>
            {
                var inUse = Convert.ToInt32(_db.Scalar(connection, @"
SELECT (SELECT COUNT(1) FROM customers c WHERE c.place_id = @id AND c.active = 1)
     + (SELECT COUNT(1) FROM suppliers s WHERE s.place_id = @id AND s.active = 1);", new { id }) ?? 0);

                if (!active && inUse > 0)
                {
                    throw new ValidationException("This place is still written on " + inUse
                        + (inUse == 1 ? " record. Move that record first." : " records. Move those records first."));
                }

                _db.Execute(connection, "UPDATE places SET active = @active WHERE id = @id;",
                    new { active = active ? 1 : 0, id });
                _audit.Record(connection, actor, "Places", active ? "restore" : "put-away", "places",
                    id.ToString());
                return 1;
            }, outcome);

            return ServiceResult<int>.Success(1);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<int>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("A place could not be changed.", exception);
            return new ServiceResult<int>
            {
                Error = outcome.NoCommitConfirmed ? "The place was not changed."
                    : "The place change is unconfirmed. Reopen the list before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed
            };
        }
    }

    /// <summary>
    /// The one cleaning rule: trimmed, inner spaces collapsed. Two names that differ only by stray
    /// spaces are the same place, and the shop should not get two dropdown lines for it.
    /// </summary>
    public static string CleanName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var words = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words);
    }
}
