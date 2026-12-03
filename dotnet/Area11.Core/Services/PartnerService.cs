using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>Customers and suppliers: the two account books (Spec 9.1, 17).</summary>
public sealed class PartnerService
{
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
SELECT id, name, phone, category, credit_limit_paisa, balance_paisa, loyalty_points, photo, active,
       IFNULL(place_id, 0) AS placeId
FROM customers
WHERE active = 1
  AND (@term = '' OR name LIKE @like OR IFNULL(phone, '') LIKE @like)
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
    /// A new customer with its answers and, optionally, a photo chosen on the same form. The photo
    /// joins the gallery inside the same transaction, before the answers are validated; a
    /// confirmed rollback permits copy cleanup; unknown outcomes retain the copy for verification.
    /// </summary>
    public ServiceResult<int> CreateCustomer(User actor, string name, string? phone, string category,
        IReadOnlyDictionary<int, string?>? customValues = null, string? stagedPhotoPath = null,
        int? placeId = null, long? creditLimitPaisa = null, string? notes = null)
    {
        var outcome = new TransactionOutcome();
        ServiceResult<int> Refuse(string error) => new() { Error = error, NoCommitConfirmed = true };
        var clean = (name ?? string.Empty).Trim();
        if (clean.Length < 2)
        {
            return Refuse("Enter the customer's name.");
        }

        var type = (category ?? "normal").Trim().ToLowerInvariant();
        if (type is not ("normal" or "vip" or "doctor"))
        {
            type = "normal";
        }

        var cleanPhone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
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
INSERT INTO customers(name, phone, category, credit_limit_paisa, balance_paisa, loyalty_points, stars, active, created_at, place_id, notes)
VALUES(@name, @phone, @category, @limit, 0, 0, 1, 1, @at, @place, @notes);",
                    new
                    {
                        name = clean,
                        phone = cleanPhone,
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
    /// Corrects a customer's name, phone, category and - owner or manager only - credit limit (F-11).
    ///
    /// The three promises:
    ///   • **nothing else moves.** The udhaar is history, not an editable field; this method never
    ///     touches `balance_paisa`, so the khata page still says "Books match" after an edit.
    ///   • **the limit is money, the phone is not.** A cashier may fix a name or a phone (the counter
    ///     cannot work with a wrong number), but a limit that really changes needs the owner or a
    ///     manager - and a refusal changes **nothing**, not even the name in the same form.
    ///   • **allowed with a warning, not blocked.** A limit below the udhaar, or a phone two
    ///     customers share, is the owner's business: it is saved and said out loud (U-30 spirit).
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

        if (input.CreditLimitPaisa is < 0)
        {
            return Refuse("The credit limit cannot be negative. Use 0 for no limit.");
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
                SnapshotReadAccess.Require(_db, connection, permissions, actor, Modules.Customers);
                var record = _db.QuerySingle<Customer>(connection,
                    "SELECT id,name,phone,category,credit_limit_paisa,photo,active,IFNULL(place_id,0) AS placeId FROM customers WHERE id=@id AND active=1;", new { id });
                if (record is null) return ServiceResult<RecordEditForm<Customer>>.Fail("That customer is no longer active. Refresh the list.");
                var extra = new CustomFieldService(_db, _audit, permissions, _log).EditorSnapshot(actor, CustomFieldEntity.Customer, id);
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
SELECT id AS id, name AS name, phone AS phone, category AS category,
       credit_limit_paisa AS creditLimitPaisa, balance_paisa AS balancePaisa
FROM customers
WHERE id = @id AND active = 1;",
            new { id = input.Id });

        if (row is null)
        {
            return Refuse("That customer no longer exists - refresh the list.");
        }

        // Preserve old customers who already lack a phone on an unrelated edit, but do not allow
        // an existing phone to be removed once the owner has made the field required.
        if (phone is null && !string.IsNullOrWhiteSpace(row.Phone)
            && NativeFieldPolicyService.IsRequired(_db, connection, "customer.phone"))
            return Refuse("Customer phone is required by the owner's field settings.");

        var result = new CustomerEditResult
        {
            Id = row.Id,
            Name = name,
            OldLimitPaisa = row.CreditLimitPaisa,
            CreditLimitPaisa = row.CreditLimitPaisa
        };

        // The limit only moves when the form really sends a different number.
        if (input.CreditLimitPaisa is long wanted && wanted != row.CreditLimitPaisa)
        {
            if (!actor.CanManage)
            {
                return Refuse(
                    "Only the owner or a manager can change a credit limit. Nothing was changed.");
            }

            result.LimitChanged = true;
            result.CreditLimitPaisa = wanted;

            if (wanted > 0 && row.BalancePaisa > wanted)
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

            _db.Execute(connection, @"
UPDATE customers
SET name = @name, phone = @phone, category = @category, credit_limit_paisa = @limit,
    place_id = @place
WHERE id = @id;",
                new
                {
                    name,
                    phone,
                    category,
                    limit = result.CreditLimitPaisa,
                    place = wantedPlace > 0 ? wantedPlace : (int?)null,
                    id = row.Id
                });
        }
        else
        {
            _db.Execute(connection, @"
UPDATE customers
SET name = @name, phone = @phone, category = @category, credit_limit_paisa = @limit
WHERE id = @id;",
                new
                {
                    name,
                    phone,
                    category,
                    limit = result.CreditLimitPaisa,
                    id = row.Id
                });
        }

        // Old → new, only the fields that moved, in the same transaction (Spec 22.4).
        _audit.RecordChange(connection, actor, "Customers", "update", "customers", row.Id.ToString(),
            new { row.Name, row.Phone, row.Category, row.CreditLimitPaisa },
            new { Name = name, Phone = phone, Category = category, CreditLimitPaisa = result.CreditLimitPaisa });

        return ServiceResult<CustomerEditResult>.Success(result);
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
SELECT id, name, agency, phone, balance_paisa, notes, active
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
        IReadOnlyDictionary<int, string?>? customValues = null, string? stagedPhotoPath = null)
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
                _db.Execute(connection, @"
INSERT INTO suppliers(name, agency, phone, balance_paisa, active, created_at)
VALUES(@name, @agency, @phone, 0, 1, @at);",
                    new
                    {
                        name = clean,
                        agency = string.IsNullOrWhiteSpace(agency) ? null : agency.Trim(),
                        phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
                        at = Clock.Now()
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
                    newValue: $"{{\"name\":\"{clean}\"}}");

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
