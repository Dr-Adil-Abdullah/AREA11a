using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>Customers and suppliers: the two account books (Spec 9.1, 17).</summary>
public sealed class PartnerService
{
    /// <summary>Rs 10,000 in paisa; applies to newly created suppliers only, never existing rows.</summary>
    public const long DefaultNewSupplierCreditLimitPaisa = 1_000_000;

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly LogService _log;
    private readonly string? _photosFolder;

    /// <param name="photosFolder">Tests pass their own folder; the shop uses %ProgramData%\Area11\photos.</param>
    public PartnerService(Database db, AuditService audit, LogService log, string? photosFolder = null)
    {
        _db = db;
        _audit = audit;
        _log = log;
        _photosFolder = photosFolder;
    }

    private PhotoService Photos() =>
        new(_db, _audit, new PermissionService(_db, _log, _audit), _log, _photosFolder);

    public ServiceResult<List<Customer>> GetCustomers(string? search = null, User? actor = null)
    {
        try
        {
            if (_db.Sessions.Enabled)
            {
                _db.Sessions.Require(actor);
                var permissions = new PermissionService(_db, _log, _audit);
                if (!permissions.Can(actor, Modules.Customers) && !permissions.Can(actor, Modules.Pos))
                    throw new ValidationException("Current workflow access is required to read this list.");
            }
            var term = (search ?? string.Empty).Trim();

            using var connection = _db.Open();
            var rows = _db.Query<Customer>(connection, @"
SELECT id, name, phone, phone2, address, category, credit_limit_paisa, balance_paisa, loyalty_points, photo, active,
       IFNULL(place_id, 0) AS placeId, notes, IFNULL(is_owner, 0) AS isOwner
FROM customers
WHERE active = 1
  AND IFNULL(is_owner, 0) = 0
  AND (@term = '' OR name LIKE @like OR IFNULL(phone, '') LIKE @like
       OR IFNULL(phone2, '') LIKE @like OR IFNULL(address, '') LIKE @like
       OR EXISTS (SELECT 1 FROM places p WHERE p.id = customers.place_id AND p.name LIKE @like))
ORDER BY name COLLATE NOCASE;",
                new { term, like = $"%{term}%" });

            return ServiceResult<List<Customer>>.Success(rows);
        }
        catch (Exception exception)
        {
            _log.Error("Customers could not be loaded.", exception);
            return ServiceResult<List<Customer>>.Fail("Customers could not be loaded.");
        }
    }

    /// <summary>
    /// Reads the owner's separately marked account. It is intentionally absent from ordinary customer
    /// pickers; the owner opens it through an explicit desktop action instead.
    /// </summary>
    public ServiceResult<Customer> GetOwnerCustomer(User actor)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                OwnerAccess.Require(_db, connection, actor);
                var rows = ReadOwnerCustomers(connection);
                if (rows.Count == 0)
                    return ServiceResult<Customer>.Fail("The owner's khata has not been set up yet.");
                if (rows.Count > 1)
                    return ServiceResult<Customer>.Fail("More than one customer is marked as the owner's khata. Review the marked rows before billing.");
                if (!rows[0].Active)
                    return ServiceResult<Customer>.Fail("The owner's khata is inactive. Review it on the Customers page before billing.");

                // The mark is not a price tier, even if an old row has a stale category value.
                rows[0].Category = "normal";
                return ServiceResult<Customer>.Success(rows[0]);
            });
        }
        catch (ValidationException exception)
        {
            return ServiceResult<Customer>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The owner's khata could not be loaded.", exception);
            return ServiceResult<Customer>.Fail("The owner's khata could not be loaded. Refresh and try again.");
        }
    }

    /// <summary>
    /// Opens or creates the single owner-marked customer row. The row is a normal customer for
    /// ledger arithmetic; ordinary lists stay clear, and this explicit owner-only route supplies it
    /// to the POS or khata page when needed.
    /// </summary>
    public ServiceResult<Customer> EnsureOwnerCustomer(User actor)
    {
        var outcome = new TransactionOutcome();
        try
        {
            var customer = _db.Tx(connection =>
            {
                var current = OwnerAccess.Require(_db, connection, actor);
                var rows = ReadOwnerCustomers(connection);
                if (rows.Count > 1)
                    throw new ValidationException("More than one customer is marked as the owner's khata. Review the marked rows before using this account.");

                if (rows.Count == 1)
                {
                    var existing = rows[0];
                    if (!existing.Active)
                        throw new ValidationException("The owner's khata is inactive. Review it on the Customers page before using it.");
                    if (!string.Equals(existing.Category, "normal", StringComparison.OrdinalIgnoreCase))
                    {
                        _db.Execute(connection, "UPDATE customers SET category = 'normal' WHERE id = @id;", new { id = existing.Id });
                        _audit.RecordChange(connection, current, "Customers", "owner_khata_normalized", "customers",
                            existing.Id.ToString(), new { category = existing.Category }, new { category = "normal" });
                        existing.Category = "normal";
                    }
                    return existing;
                }

                var name = (current.Name ?? string.Empty).Trim();
                if (name.Length < 2)
                    throw new ValidationException("Set a name on the owner account before creating the owner's customer khata.");

                _db.Execute(connection, @"
INSERT INTO customers(name, phone, category, credit_limit_paisa, balance_paisa, loyalty_points,
                      stars, active, created_at, is_owner)
VALUES(@name, NULL, 'normal', 0, 0, 0, 1, 1, @at, 1);",
                    new { name, at = Clock.Now() });
                var id = (int)_db.NextId(connection);
                _audit.Record(connection, current, "Customers", "create", "customers", id.ToString(),
                    newValue: System.Text.Json.JsonSerializer.Serialize(
                        new { name, category = "normal", isOwner = true }, Json.WriterOptions));

                return ReadOwnerCustomers(connection).FirstOrDefault(row => row.Id == id)
                    ?? throw new ValidationException("The owner's khata row could not be read back after creation.");
            }, outcome);

            return ServiceResult<Customer>.Success(customer);
        }
        catch (ValidationException exception)
        {
            return new ServiceResult<Customer>
            {
                Error = outcome.NoCommitConfirmed ? exception.Message
                    : "The owner's khata result is unconfirmed. Verify the marked customer before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed
            };
        }
        catch (Exception exception)
        {
            _log.Error("The owner's khata could not be prepared.", exception);
            return new ServiceResult<Customer>
            {
                Error = outcome.NoCommitConfirmed ? "The owner's khata could not be saved. Refresh before retrying."
                    : "The owner's khata result is unconfirmed. Verify the marked customer before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed
            };
        }
    }

    private List<Customer> ReadOwnerCustomers(Microsoft.Data.Sqlite.SqliteConnection connection) =>
        _db.Query<Customer>(connection, @"
SELECT id, name, phone, phone2, address, category, credit_limit_paisa AS creditLimitPaisa,
       balance_paisa AS balancePaisa, loyalty_points AS loyaltyPoints, photo, active,
       IFNULL(place_id, 0) AS placeId, notes, IFNULL(is_owner, 0) AS isOwner
FROM customers WHERE IFNULL(is_owner, 0) = 1 ORDER BY id;");

    private Customer? FindPossibleDuplicateDoctor(Microsoft.Data.Sqlite.SqliteConnection connection,
        string name, string? phone, string? address)
    {
        var nameKey = DoctorIdentityText(name);
        if (nameKey.Length == 0) return null;
        var phoneKey = DoctorIdentityText(phone);
        var addressKey = DoctorIdentityText(address);
        var doctors = _db.Query<Customer>(connection, @"
SELECT id, name, phone, address, category
FROM customers
WHERE active = 1 AND IFNULL(is_owner, 0) = 0 AND LOWER(IFNULL(category, '')) = 'doctor'
ORDER BY name COLLATE NOCASE, id;");

        return doctors.FirstOrDefault(doctor =>
        {
            if (!string.Equals(nameKey, DoctorIdentityText(doctor.Name), StringComparison.OrdinalIgnoreCase)) return false;
            if (phoneKey.Length > 0)
                return string.Equals(phoneKey, DoctorIdentityText(doctor.Phone), StringComparison.OrdinalIgnoreCase);
            if (addressKey.Length > 0)
                return string.Equals(addressKey, DoctorIdentityText(doctor.Address), StringComparison.OrdinalIgnoreCase);
            return true;
        });
    }

    private static string DoctorIdentityText(string? value) =>
        string.Join(" ", (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string DuplicateDoctorMessage(Customer doctor) =>
        "A Doctor with this name and matching phone, matching clinic/address when no phone is given, or no distinguishing contact is already saved: "
        + doctor.Name + " (#" + doctor.Id + "). Select that Doctor, or enter a distinct phone (or a distinct clinic/address if no phone is available) for another person.";

    /// <summary>
    /// A new customer with its answers and, optionally, a photo chosen on the same form. The photo
    /// joins the gallery inside the same transaction, before the answers are validated; a
    /// confirmed rollback permits copy cleanup; unknown outcomes retain the copy for verification.
    /// </summary>
    public ServiceResult<int> CreateCustomer(User actor, string name, string? phone, string category,
        IReadOnlyDictionary<int, string?>? customValues = null, string? stagedPhotoPath = null,
        int? placeId = null, long? creditLimitPaisa = null, string? notes = null,
        string? phone2 = null, string? address = null)
    {
        var outcome = new TransactionOutcome();
        ServiceResult<int> Refuse(string error) => new() { Error = error, NoCommitConfirmed = true };
        var clean = (name ?? string.Empty).Trim();
        if (clean.Length < 2)
        {
            return Refuse("Enter the customer's name.");
        }
        if (creditLimitPaisa is < 0)
        {
            return Refuse("The credit limit cannot be negative. Use 0 to block new credit.");
        }

        var type = (category ?? "normal").Trim().ToLowerInvariant();
        if (type is not ("normal" or "vip" or "doctor"))
        {
            type = "normal";
        }

        var cleanPhone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        var cleanPhone2 = string.IsNullOrWhiteSpace(phone2) ? null : phone2.Trim();
        var cleanAddress = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        if (cleanPhone2 is { Length: > 60 }) return Refuse("The second phone must be 60 characters or fewer.");
        if (cleanAddress is { Length: > 2000 }) return Refuse("The customer address must be 2000 characters or fewer.");
        var staged = string.IsNullOrWhiteSpace(stagedPhotoPath) ? null : stagedPhotoPath.Trim();

        string? stagedCopy = null;
        try
        {
            if (staged is not null)
            {
                var stagedError = Photos().ValidateSource(staged);
                if (stagedError is not null)
                {
                    return Refuse(stagedError);
                }
            }

            if (type == "doctor")
            {
                using var doctorLookup = _db.Open();
                if (FindPossibleDuplicateDoctor(doctorLookup, clean, cleanPhone, cleanAddress) is { } existingDoctor)
                    return Refuse(DuplicateDoctorMessage(existingDoctor));
            }

            // A phone number is how the shop finds a person's khata. Two rows with the same number
            // split one family's debt in two, and at the counter nobody can tell which row to
            // collect from - so the second one is refused and the cashier is sent to the first
            // (D-50). Empty is allowed unless the owner requires this field.
            if (cleanPhone is not null)
            {
                using var look = _db.Open();
                var owner = _db.QuerySingle<string>(look, @"
SELECT name FROM customers
WHERE active = 1 AND IFNULL(phone, '') = @phone
LIMIT 1;",
                    new { phone = cleanPhone });

                if (!string.IsNullOrEmpty(owner))
                {
                    return Refuse(
                        "That phone number already belongs to " + owner
                        + ". Open that customer to put the sale on their khata, or leave the phone empty.");
                }
            }

            var id = _db.Tx(connection =>
            {
                if (creditLimitPaisa is > 0)
                    SnapshotReadAccess.Require(_db, connection, new PermissionService(_db, _log, _audit), actor, Modules.CustomersCreditLimit);
                // Recheck the Doctor identity after BEGIN IMMEDIATE as well, so a second counter cannot
                // race the live-search preflight and create the same contact twice.
                if (type == "doctor" && FindPossibleDuplicateDoctor(connection, clean, cleanPhone, cleanAddress) is { } existingDoctor)
                    throw new ValidationException(DuplicateDoctorMessage(existingDoctor));
                // The early lookup is only a friendly preflight. Recheck after BEGIN IMMEDIATE:
                // two pages/connections must not both pass the preflight and create the same phone.
                if (cleanPhone is not null && _db.QuerySingle<string>(connection,
                    "SELECT name FROM customers WHERE active=1 AND IFNULL(phone,'')=@phone LIMIT 1;",
                    new { phone = cleanPhone }) is { } existingPhoneOwner)
                    throw new ValidationException("That phone number already belongs to " + existingPhoneOwner + ". Open that customer or leave the phone empty.");
                if (cleanPhone is null && NativeFieldPolicyService.IsRequired(_db, connection, "customer.phone"))
                    throw new ValidationException("Customer phone is required by the owner's field settings.");
                // Owner's point D: the server decides whether the place id is real. A stale id from a
                // list that was changed on another counter is refused here, not stored as a dead
                // reference - the same "ask the database, not the screen" rule as everywhere else.
                if (placeId is int wantedPlace && wantedPlace > 0)
                {
                    var placeExists = Convert.ToInt32(_db.Scalar(connection,
                        "SELECT COUNT(1) FROM places WHERE id = @id AND IFNULL(active, 1) = 1;",
                        new { id = wantedPlace }) ?? 0);
                    if (placeExists == 0)
                        throw new ValidationException("That place is no longer in the list. Pick it again.");
                }

                _db.Execute(connection, @"
INSERT INTO customers(name, phone, phone2, address, category, credit_limit_paisa, balance_paisa,
                      loyalty_points, stars, active, created_at, place_id, notes, is_owner)
VALUES(@name, @phone, @phone2, @address, @category, @limit, 0, 0, 1, 1, @at, @place, @notes, 0);",
                    new
                    {
                        name = clean,
                        phone = cleanPhone,
                        phone2 = cleanPhone2,
                        address = cleanAddress,
                        category = type,
                        limit = creditLimitPaisa is > 0 ? creditLimitPaisa.Value : 0,
                        at = Clock.Now(),
                        place = placeId is > 0 ? placeId : null,
                        notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
                    });

                var newId = (int)_db.NextId(connection);
                if (staged is not null)
                {
                    var attached = Photos().AddInTransaction(connection, actor, PhotoEntity.Customer, newId, staged, out stagedCopy);
                    if (!attached.Ok) throw new ValidationException(attached.Error ?? "The photo could not be attached.");
                }
                var custom = new CustomFieldService(_db, _audit, new PermissionService(_db, _log, _audit), _log);
                var answers = custom.SaveNewRecordValuesInTransaction(connection, actor, CustomFieldEntity.Customer, newId, customValues);
                if (!answers.Ok) throw new ValidationException(answers.Error ?? "Customer extra fields could not be saved.");

                _audit.Record(connection, actor, "Customers", "create", "customers", newId.ToString(),
                    newValue: $"{{\"name\":\"{clean}\",\"category\":\"{type}\"}}");

                return newId;
            }, outcome);

            return ServiceResult<int>.Success(id);
        }
        catch (ValidationException exception)
        {
            PhotoService.DiscardCopy(stagedCopy, outcome, _log);
            return new ServiceResult<int> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The record outcome is unconfirmed. Any staged photo copy was retained; verify records and gallery before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            PhotoService.DiscardCopy(stagedCopy, outcome, _log);
            _log.Error("A customer could not be created.", exception);
            return new ServiceResult<int> { Error = outcome.NoCommitConfirmed ? "The customer was not saved. Any leftover photo copy is logged."
                : "The record outcome is unconfirmed. Any staged photo copy was retained; verify records and gallery before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>
    /// Corrects a customer's name, phone, category and - owner or separately granted credit-limit permission - limit (F-11).
    ///
    /// The three promises:
    ///   • **nothing else moves.** The udhaar is history, not an editable field; this method never
    ///     touches `balance_paisa`, so the khata page still says "Books match" after an edit.
    ///   • **the limit is money, the phone is not.** A cashier may fix a name or a phone (the counter
    ///     cannot work with a wrong number), but a limit that really changes needs the owner or a
    ///     person explicitly granted CustomersCreditLimit - and refusal changes **nothing**, not even the name in the same form.
    ///   • **the edit is allowed with a warning, not blocked.** A limit below the udhaar, or a phone
    ///     two customers share, is saved and said out loud; the separate sale-posting hard check remains.
    /// </summary>
    public ServiceResult<CustomerEditResult> UpdateCustomer(User actor, CustomerEditInput input,
        IReadOnlyDictionary<int, string?>? customValues = null, EditVersion? expected = null)
    {
        var outcome = new TransactionOutcome();
        ServiceResult<CustomerEditResult> Refuse(string error) => new()
        {
            Error = outcome.NoCommitConfirmed ? error
                : "The customer save outcome is unconfirmed. Verify the record and extra fields before retrying.",
            NoCommitConfirmed = outcome.NoCommitConfirmed
        };
        if (input is null)
        {
            return Refuse("Nothing to save.");
        }

        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length < 2)
        {
            return Refuse("Enter the customer's name (at least two letters).");
        }

        var category = (input.Category ?? "normal").Trim().ToLowerInvariant();
        if (category is not ("normal" or "vip" or "doctor"))
        {
            category = "normal";
        }

        var phone = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim();
        if (input.Phone2 is { Length: > 60 }) return Refuse("The second phone must be 60 characters or fewer.");
        if (input.Address is { Length: > 2000 }) return Refuse("The customer address must be 2000 characters or fewer.");

        if (input.CreditLimitPaisa is < 0)
        {
            return Refuse("The credit limit cannot be negative. Use 0 to block new credit.");
        }

        try
        {
            return _db.Tx(connection =>
            {
                actor = SnapshotReadAccess.Require(_db, connection, new PermissionService(_db, _log, _audit), actor, Modules.Customers);
                EditConcurrency.Require(_db, connection, EditConcurrency.Customer, input.Id, expected);
                var result = SaveCustomer(connection, actor, input, name, phone, category);
                if (!result.Ok || customValues is null) return result;
                var custom = new CustomFieldService(_db, _audit, new PermissionService(_db, _log, _audit), _log);
                var answers = custom.SaveValuesInTransaction(connection, actor, CustomFieldEntity.Customer, input.Id, customValues);
                if (!answers.Ok) throw new ValidationException(answers.Error ?? "Customer extra fields could not be saved.");
                return result;
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return Refuse(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The customer " + input.Id + " could not be updated.", exception);
            return Refuse("The customer could not be saved. Nothing was changed.");
        }
    }

    public ServiceResult<RecordEditForm<Customer>> LoadCustomerEditForm(User actor, int id)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                var permissions = new PermissionService(_db, _log, _audit);
                var reader = SnapshotReadAccess.Require(_db, connection, permissions, actor, Modules.Customers);
                var record = _db.QuerySingle<Customer>(connection,
                    "SELECT id,name,phone,phone2,address,category,credit_limit_paisa,photo,active,IFNULL(place_id,0) AS placeId, notes, IFNULL(is_owner,0) AS isOwner FROM customers WHERE id=@id AND active=1;", new { id });
                if (record is null) return ServiceResult<RecordEditForm<Customer>>.Fail("That customer is no longer active. Refresh the list.");
                if (record.IsOwner) OwnerAccess.Require(_db, connection, reader);
                var extra = new CustomFieldService(_db, _audit, permissions, _log).EditorSnapshot(reader, CustomFieldEntity.Customer, id);
                if (!extra.Ok || extra.Value is null) return ServiceResult<RecordEditForm<Customer>>.Fail(extra.Error ?? "Extra fields could not be loaded.");
                return ServiceResult<RecordEditForm<Customer>>.Success(new RecordEditForm<Customer>
                { Record = record, Extra = extra.Value, Version = EditConcurrency.Capture(_db, connection, EditConcurrency.Customer, id) });
            });
        }
        catch (Exception exception)
        {
            _log.Error("Customer editor snapshot failed.", exception);
            return ServiceResult<RecordEditForm<Customer>>.Fail("The customer editor could not be loaded. Refresh before editing.");
        }
    }

    private ServiceResult<CustomerEditResult> SaveCustomer(
        Microsoft.Data.Sqlite.SqliteConnection connection,
        User actor,
        CustomerEditInput input,
        string name,
        string? phone,
        string category)
    {
        // Every returned refusal below precedes the first UPDATE/audit; no parent write ran.
        ServiceResult<CustomerEditResult> Refuse(string error) => new() { Error = error, NoCommitConfirmed = true };
        // The public Customer model is reused on purpose: Dapper is happiest with a public type, and
        // there is no second row class to keep in step with the schema.
        var row = _db.QuerySingle<Customer>(connection, @"
SELECT id AS id, name AS name, phone AS phone, phone2 AS phone2, address AS address, category AS category,
       credit_limit_paisa AS creditLimitPaisa, balance_paisa AS balancePaisa, notes AS notes,
       IFNULL(is_owner, 0) AS isOwner
FROM customers
WHERE id = @id AND active = 1;",
            new { id = input.Id });

        if (row is null)
        {
            return Refuse("That customer no longer exists - refresh the list.");
        }
        if (row.IsOwner) OwnerAccess.Require(_db, connection, actor);
        if (row.IsOwner && category != "normal")
            return Refuse("The owner's khata must stay a normal customer account, not a VIP or Doctor price tier.");

        // Preserve old customers who already lack a phone on an unrelated edit, but do not allow
        // an existing phone to be removed once the owner has made the field required.
        if (phone is null && !string.IsNullOrWhiteSpace(row.Phone)
            && NativeFieldPolicyService.IsRequired(_db, connection, "customer.phone"))
            return Refuse("Customer phone is required by the owner's field settings.");

        // Null means a legacy caller did not know these fields; an explicit empty value clears it.
        // No value is inferred from the note or the customer's area.
        var storedPhone2 = input.Phone2 is null
            ? row.Phone2
            : (string.IsNullOrWhiteSpace(input.Phone2) ? null : input.Phone2.Trim());
        var storedAddress = input.Address is null
            ? row.Address
            : (string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim());

        var result = new CustomerEditResult
        {
            Id = row.Id,
            Name = name,
            OldLimitPaisa = row.CreditLimitPaisa,
            CreditLimitPaisa = row.CreditLimitPaisa,
            Phone2 = storedPhone2,
            Address = storedAddress
        };

        // The limit only moves when the form really sends a different number.
        if (input.CreditLimitPaisa is long wanted && wanted != row.CreditLimitPaisa)
        {
            if (!new PermissionService(_db, _log, _audit).Can(actor, Modules.CustomersCreditLimit))
            {
                return Refuse(
                    "Changing a credit limit requires the separate credit-limit permission. Nothing was changed.");
            }

            result.LimitChanged = true;
            result.CreditLimitPaisa = wanted;

            if (row.BalancePaisa > wanted)
            {
                result.Warnings.Add("The udhaar " + Money.Format(row.BalancePaisa) + " is above the new limit "
                    + Money.Format(wanted) + " - the next credit bill will be refused until it comes down.");
            }
        }

        if (phone is not null)
        {
            var shared = _db.Query<string>(connection, @"
SELECT name FROM customers
WHERE active = 1 AND id <> @id AND IFNULL(phone, '') <> '' AND phone = @phone
ORDER BY name COLLATE NOCASE;",
                new { id = row.Id, phone });

            if (shared.Count > 0)
            {
                result.Warnings.Add("The phone " + phone + " is also on " + string.Join(", ", shared)
                    + " - a search by phone will show both.");
            }
        }

        // Point D: a null PlaceId means "leave the place alone" - an older caller (a phone fix from
        // another page) must not silently wipe the area. 0 is a real instruction: the place is cleared.
        if (input.PlaceId is int wantedPlace)
        {
            if (wantedPlace > 0)
            {
                var placeExists = Convert.ToInt32(_db.Scalar(connection,
                    "SELECT COUNT(1) FROM places WHERE id = @id AND IFNULL(active, 1) = 1;",
                    new { id = wantedPlace }) ?? 0);
                if (placeExists == 0)
                    throw new ValidationException("That place is no longer in the list. Pick it again.");
            }

            // Point G: the note follows the same rule as the place - null leaves it, "" clears it.
            // The two flags only choose which UPDATE runs; the money and the text are always the
            // same values that were just validated, never re-read.
            var noteMoves = input.Notes is not null;
            var storedNote = noteMoves ? (string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim()) : row.Notes;

            _db.Execute(connection, @"
UPDATE customers
SET name = @name, phone = @phone, phone2 = @phone2, address = @address,
    category = @category, credit_limit_paisa = @limit, place_id = @place, notes = @notes
WHERE id = @id;",
                new
                {
                    name,
                    phone,
                    phone2 = storedPhone2,
                    address = storedAddress,
                    category,
                    limit = result.CreditLimitPaisa,
                    place = wantedPlace > 0 ? wantedPlace : (int?)null,
                    notes = storedNote,
                    id = row.Id
                });

            result.Notes = storedNote;
            result.NoteChanged = noteMoves && !string.Equals(row.Notes, storedNote, StringComparison.Ordinal);
        }
        else
        {
            // Point G: same note rule on the no-place branch - writing it here too keeps ONE shape
            // of customer row no matter which combination of fields the form happened to send.
            var noteMoves = input.Notes is not null;
            var storedNote = noteMoves ? (string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim()) : row.Notes;

            _db.Execute(connection, @"
UPDATE customers
SET name = @name, phone = @phone, phone2 = @phone2, address = @address,
    category = @category, credit_limit_paisa = @limit, notes = @notes
WHERE id = @id;",
                new
                {
                    name,
                    phone,
                    phone2 = storedPhone2,
                    address = storedAddress,
                    category,
                    limit = result.CreditLimitPaisa,
                    notes = storedNote,
                    id = row.Id
                });

            result.Notes = storedNote;
            result.NoteChanged = noteMoves && !string.Equals(row.Notes, storedNote, StringComparison.Ordinal);
        }

        // Old → new, only the fields that moved, in the same transaction (Spec 22.4).
        _audit.RecordChange(connection, actor, "Customers", "update", "customers", row.Id.ToString(),
            new { row.Name, row.Phone, row.Phone2, row.Address, row.Category, row.CreditLimitPaisa, row.Notes },
            new { Name = name, Phone = phone, Phone2 = result.Phone2, Address = result.Address,
                Category = category, CreditLimitPaisa = result.CreditLimitPaisa, result.Notes });

        return ServiceResult<CustomerEditResult>.Success(result);
    }

    /// <summary>
    /// Corrects a supplier (owner's point E, 2026-12-03): name, phone, agency, city, limit and note.
    ///
    /// Until today a supplier could be created and never corrected - a typo in a company's name or a
    /// wrong phone number stayed forever. This is the one door that fixes it.
    ///
    /// The three promises, the same ones the customer editor keeps:
    ///   • **nothing else moves.** `balance_paisa` and `opening_balance_paisa` are history; this
    ///     method cannot reach them, so a correction can never change what the shop owes.
    ///   • **null leaves a field alone, 0 blocks new credit.** A cashier-page phone fix that knows
    ///     nothing about cities or limits must not wipe them; an explicit 0 is a hard zero ceiling.
    ///   • **a refusal changes nothing** - permission, the name rule, the place check, the
    ///     concurrency check and the update all sit in one transaction, and the old→new line lands
    ///     in the black box in the same commit.
    /// </summary>
    public ServiceResult<SupplierEditResult> UpdateSupplier(User actor, SupplierEditInput input,
        IReadOnlyDictionary<int, string?>? customValues = null)
    {
        var outcome = new TransactionOutcome();
        ServiceResult<SupplierEditResult> Refuse(string error) => new()
        {
            Error = outcome.NoCommitConfirmed ? error
                : "The supplier save outcome is unconfirmed. Verify the record before retrying.",
            NoCommitConfirmed = outcome.NoCommitConfirmed
        };
        if (input is null) return Refuse("Nothing to save.");

        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length < 2) return Refuse("Enter the supplier's name (at least two letters).");
        if (name.Length > 120) return Refuse("That name is too long. Keep it under 120 letters.");
        if (input.CreditLimitPaisa is < 0) return Refuse("The credit limit cannot be negative. Use 0 to block new credit.");

        var phone = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim();
        var agency = string.IsNullOrWhiteSpace(input.Agency) ? null : input.Agency.Trim();
        var notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();

        try
        {
            var result = _db.Tx(connection =>
            {
                var permissions = new PermissionService(_db, _log, _audit);
                if (!permissions.Can(actor, Modules.Suppliers) || !actor.CanManage)
                    throw new ValidationException("Only the owner or a manager can correct a supplier.");
                if (_db.Sessions.Enabled) _db.Sessions.Require(actor);

                var row = _db.QuerySingle<Supplier>(connection, @"
SELECT id AS id, name AS name, phone AS phone, agency AS agency, balance_paisa AS balancePaisa,
       notes AS notes, address AS address, IFNULL(place_id, 0) AS placeId,
       IFNULL(credit_limit_paisa, 0) AS creditLimitPaisa, active AS active
FROM suppliers WHERE id = @id AND active = 1;", new { id = input.Id })
                    ?? throw new ValidationException("That supplier is no longer active. Refresh the list.");

                EditConcurrency.Require(_db, connection, EditConcurrency.Supplier, row.Id, input.Expected);

                // Point E: a second supplier with one name is allowed (two depots of one agency, or a
                // name the CSV import already brought in) but it is SAID OUT LOUD, because the counter
                // then has two rows to choose from when paying one company. This used to refuse; the
                // CI lesson in migration 045 is that a shop may legitimately already have this shape.
                var sameName = _db.QuerySingle<string>(connection, @"
SELECT name FROM suppliers
WHERE active = 1 AND id <> @id AND name = @name COLLATE NOCASE LIMIT 1;",
                    new { id = row.Id, name });

                var placeError = NativeFieldPolicyService.RequiredTextError(_db, connection, "supplier.agency", "Supplier agency", agency);
                if (placeError is not null) throw new ValidationException(placeError);

                var placeId = input.PlaceId ?? row.PlaceId;
                if (placeId > 0)
                {
                    var placeExists = Convert.ToInt32(_db.Scalar(connection,
                        "SELECT COUNT(1) FROM places WHERE id = @id AND IFNULL(active, 1) = 1;",
                        new { id = placeId }) ?? 0);
                    if (placeExists == 0)
                        throw new ValidationException("That place is no longer in the list. Pick it again.");
                }

                var limit = input.CreditLimitPaisa ?? row.CreditLimitPaisa;

                // Point G: the address follows the note's rule - null leaves it, "" clears it.
                var address = input.Address is null
                    ? row.Address
                    : (string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim());

                _db.Execute(connection, @"
UPDATE suppliers
SET name = @name, phone = @phone, agency = @agency, notes = @notes, address = @address,
    place_id = @place, credit_limit_paisa = @limit
WHERE id = @id;",
                    new
                    {
                        name,
                        phone,
                        agency,
                        notes,
                        address,
                        place = placeId > 0 ? placeId : (int?)null,
                        limit,
                        id = row.Id
                    });

                // Old → new, only what moved, in the same transaction (Spec 22.4).
                _audit.RecordChange(connection, actor, "Suppliers", "update", "suppliers", row.Id.ToString(),
                    new { row.Name, row.Phone, row.Agency, row.Notes, row.Address, row.PlaceId, row.CreditLimitPaisa },
                    new { Name = name, Phone = phone, Agency = agency, Notes = notes, Address = address, PlaceId = placeId, CreditLimitPaisa = limit });

                if (customValues is not null)
                {
                    var custom = new CustomFieldService(_db, _audit, permissions, _log);
                    var answers = custom.SaveValuesInTransaction(connection, actor, CustomFieldEntity.Supplier, row.Id, customValues);
                    if (!answers.Ok) throw new ValidationException(answers.Error ?? "Supplier extra fields could not be saved.");
                }

                var stored = new SupplierEditResult
                {
                    Id = row.Id,
                    Name = name,
                    Phone = phone,
                    Agency = agency,
                    Notes = notes,
                    Address = address,
                    PlaceId = placeId,
                    CreditLimitPaisa = limit
                };

                // The limit WARNS, it never refuses (owner's rule). The balance is read, not written.
                if (sameName is not null)
                    stored.Warnings.Add("Another supplier is already named " + sameName
                        + ". Two rows with one name are allowed, but when paying this company check which row the money belongs to.");

                if (limit > 0 && row.BalancePaisa > limit)
                    stored.Warnings.Add("The limit " + Money.Format(limit)
                        + " is below what the shop already owes this company (" + Money.Format(row.BalancePaisa)
                        + "). It is saved as typed; the next purchase will show the same warning.");

                return stored;
            }, outcome);

            return ServiceResult<SupplierEditResult>.Success(result);
        }
        catch (ValidationException exception)
        {
            return Refuse(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The supplier " + input.Id + " could not be updated.", exception);
            return Refuse("The supplier could not be saved. Nothing was changed.");
        }
    }

    /// <summary>What the editor must know before it opens: the stored row, its answers and a baseline.</summary>
    public ServiceResult<RecordEditForm<Supplier>> LoadSupplierEditForm(User actor, int id)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                var permissions = new PermissionService(_db, _log, _audit);
                SnapshotReadAccess.Require(_db, connection, permissions, actor, Modules.Suppliers);
                var record = _db.QuerySingle<Supplier>(connection, @"
SELECT id, name, agency, phone, balance_paisa AS balancePaisa, notes, address, active,
       IFNULL(place_id, 0) AS placeId, IFNULL(credit_limit_paisa, 0) AS creditLimitPaisa
FROM suppliers WHERE id = @id AND active = 1;", new { id });
                if (record is null)
                    return ServiceResult<RecordEditForm<Supplier>>.Fail("That supplier is no longer active. Refresh the list.");
                var extra = new CustomFieldService(_db, _audit, permissions, _log).EditorSnapshot(actor, CustomFieldEntity.Supplier, id);
                if (!extra.Ok || extra.Value is null)
                    return ServiceResult<RecordEditForm<Supplier>>.Fail(extra.Error ?? "Extra fields could not be loaded.");
                return ServiceResult<RecordEditForm<Supplier>>.Success(new RecordEditForm<Supplier>
                {
                    Record = record, Extra = extra.Value,
                    Version = EditConcurrency.Capture(_db, connection, EditConcurrency.Supplier, id)
                });
            });
        }
        catch (Exception exception)
        {
            _log.Error("Supplier editor snapshot failed.", exception);
            return ServiceResult<RecordEditForm<Supplier>>.Fail("The supplier editor could not be loaded. Refresh before editing.");
        }
    }

    public ServiceResult<List<Supplier>> GetSuppliers(User? actor = null)
    {
        try
        {
            if (_db.Sessions.Enabled)
            {
                _db.Sessions.Require(actor);
                var permissions = new PermissionService(_db, _log, _audit);
                if (!permissions.Can(actor, Modules.Suppliers) && !permissions.Can(actor, Modules.Purchases) && !permissions.Can(actor, Modules.Products))
                    throw new ValidationException("Current workflow access is required to read this list.");
            }
            using var connection = _db.Open();
            var rows = _db.Query<Supplier>(connection, @"
SELECT id, name, agency, phone, balance_paisa AS balancePaisa, notes, address, active,
       IFNULL(place_id, 0) AS placeId, IFNULL(credit_limit_paisa, 0) AS creditLimitPaisa
FROM suppliers WHERE active = 1 ORDER BY name COLLATE NOCASE;");

            return ServiceResult<List<Supplier>>.Success(rows);
        }
        catch (Exception exception)
        {
            _log.Error("Suppliers could not be loaded.", exception);
            return ServiceResult<List<Supplier>>.Fail("Suppliers could not be loaded.");
        }
    }

    /// <summary>
    /// A new supplier with its answers and, optionally, a photo chosen on the same form. The photo
    /// joins the gallery inside the same transaction, before the answers are validated; a
    /// confirmed rollback permits copy cleanup; unknown outcomes retain the copy for verification.
    /// </summary>
    public ServiceResult<int> CreateSupplier(User actor, string name, string? phone, string? agency,
        IReadOnlyDictionary<int, string?>? customValues = null, string? stagedPhotoPath = null,
        int? placeId = null, long? creditLimitPaisa = null, string? notes = null, string? address = null)
    {
        var outcome = new TransactionOutcome();
        ServiceResult<int> Refuse(string error) => new() { Error = error, NoCommitConfirmed = true };
        if (!actor.CanManage)
        {
            return Refuse("Only the owner or a manager can add suppliers.");
        }

        var clean = (name ?? string.Empty).Trim();
        if (clean.Length < 2)
        {
            return Refuse("Enter the supplier's name.");
        }
        if (creditLimitPaisa is < 0)
        {
            return Refuse("The supplier credit limit cannot be negative. Use 0 to block new credit.");
        }
        var effectiveCreditLimitPaisa = creditLimitPaisa ?? DefaultNewSupplierCreditLimitPaisa;

        var staged = string.IsNullOrWhiteSpace(stagedPhotoPath) ? null : stagedPhotoPath.Trim();
        if (staged is not null)
        {
            var stagedError = Photos().ValidateSource(staged);
            if (stagedError is not null)
            {
                return Refuse(stagedError);
            }
        }

        string? stagedCopy = null;
        try
        {
            var id = _db.Tx(connection =>
            {
                if (string.IsNullOrWhiteSpace(phone) && NativeFieldPolicyService.IsRequired(_db, connection, "supplier.phone"))
                    throw new ValidationException("Supplier phone is required by the owner's field settings.");
                var agencyError = NativeFieldPolicyService.RequiredTextError(_db, connection, "supplier.agency", "Supplier agency", agency);
                if (agencyError is not null) throw new ValidationException(agencyError);



                // The city comes from the shared place list; a stale id is refused here rather than
                // stored as a dead reference (the same rule the customer form follows).
                if (placeId is int wantedPlace && wantedPlace > 0)
                {
                    var placeExists = Convert.ToInt32(_db.Scalar(connection,
                        "SELECT COUNT(1) FROM places WHERE id = @id AND IFNULL(active, 1) = 1;",
                        new { id = wantedPlace }) ?? 0);
                    if (placeExists == 0)
                        throw new ValidationException("That place is no longer in the list. Pick it again.");
                }

                _db.Execute(connection, @"
INSERT INTO suppliers(name, agency, phone, balance_paisa, active, created_at, place_id, credit_limit_paisa, notes, address)
VALUES(@name, @agency, @phone, 0, 1, @at, @place, @limit, @notes, @address);",
                    new
                    {
                        name = clean,
                        agency = string.IsNullOrWhiteSpace(agency) ? null : agency.Trim(),
                        phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
                        at = Clock.Now(),
                        place = placeId is > 0 ? placeId : null,
                        limit = effectiveCreditLimitPaisa,
                        notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
                        address = string.IsNullOrWhiteSpace(address) ? null : address.Trim()
                    });

                var newId = (int)_db.NextId(connection);
                if (staged is not null)
                {
                    var attached = Photos().AddInTransaction(connection, actor, PhotoEntity.Supplier, newId, staged, out stagedCopy);
                    if (!attached.Ok) throw new ValidationException(attached.Error ?? "The photo could not be attached.");
                }
                var custom = new CustomFieldService(_db, _audit, new PermissionService(_db, _log, _audit), _log);
                var answers = custom.SaveNewRecordValuesInTransaction(connection, actor, CustomFieldEntity.Supplier, newId, customValues);
                if (!answers.Ok) throw new ValidationException(answers.Error ?? "Supplier extra fields could not be saved.");

                _audit.Record(connection, actor, "Suppliers", "create", "suppliers", newId.ToString(),
                    newValue: System.Text.Json.JsonSerializer.Serialize(
                        new { name = clean, creditLimitPaisa = effectiveCreditLimitPaisa }, Json.WriterOptions));

                return newId;
            }, outcome);

            return ServiceResult<int>.Success(id);
        }
        catch (ValidationException exception)
        {
            PhotoService.DiscardCopy(stagedCopy, outcome, _log);
            return new ServiceResult<int> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The record outcome is unconfirmed. Any staged photo copy was retained; verify records and gallery before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            PhotoService.DiscardCopy(stagedCopy, outcome, _log);
            _log.Error("A supplier could not be created.", exception);
            return new ServiceResult<int> { Error = outcome.NoCommitConfirmed ? "The supplier was not saved. Any leftover photo copy is logged."
                : "The record outcome is unconfirmed. Any staged photo copy was retained; verify records and gallery before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }
}
