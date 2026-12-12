using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>
/// The medical rep and the doctor's prescription (F-44, Spec §8.3.3, §10.3.2, §10.4.1, 17.5, 17.7).
///
/// Two questions live here because they share one page and one idea - **who brought this sale**:
///   * which company's rep visits on which day, so the owner can plan his day;
///   * on whose prescription a bill was sold, and what that prescription earned.
///
/// Profit is never invented: it is the same formula the report uses (Spec 21.6) -
///   sales - cost of goods sold - refunds + cost of the goods that came back to the shelf.
/// A person without the profit permission gets a dash, not a zero, because a zero would look like
/// a fact.
/// </summary>
public sealed class RepService
{
    private const int MaxNameLength = 60;
    private const int MaxPhoneLength = 30;

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;

    public RepService(Database db, AuditService audit, SettingsService settings, PermissionService permissions, LogService log)
    {
        _db = db;
        _audit = audit;
        _settings = settings;
        _permissions = permissions;
        _log = log;
    }

    /// <summary>Current page flags, without fetching companies, doctors or financial totals.</summary>
    public ServiceResult<RepAccess> CheckAccess(User? user)
    {
        try
        {
            using var connection = _db.Open();
            var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Customers, Modules.Products);
            var customers = _permissions.Can(reader, Modules.Customers);
            return ServiceResult<RepAccess>.Success(new RepAccess
            {
                Reps = _permissions.Can(reader, Modules.Products), Customers = customers,
                Profit = customers && ProfitPolicy.CanSee(_permissions, _settings, reader)
            });
        }
        catch (Exception) { return ServiceResult<RepAccess>.Fail("Current Doctor/rep access could not be confirmed."); }
    }

    // ============================== the reps ==============================

    /// <summary>Every company with its rep, ordered the way the week runs.</summary>
    public ServiceResult<List<RepCompanyRow>> ListReps(User? user)
    {
        try
        {
            using var connection = _db.Open();
            SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);

            var rows = _db.Query<RepCompanyRow>(connection, @"
SELECT id AS id, name AS name, rep_name AS repName, rep_phone AS repPhone, visit_day AS visitDay
FROM companies
WHERE active = 1
ORDER BY CASE WHEN visit_day IS NULL THEN 1 ELSE 0 END, visit_day, name COLLATE NOCASE;");

            return ServiceResult<List<RepCompanyRow>>.Success(rows);
        }
        catch (Exception exception)
        {
            _log.Error("The reps could not be loaded.", exception);
            return ServiceResult<List<RepCompanyRow>>.Fail("The reps could not be loaded.");
        }
    }

    /// <summary>
    /// Writes the rep of one company: name, phone and visit day. An empty name clears the rep -
    /// the shop changed agency, and the black box keeps the old line (D-00b).
    /// </summary>
    public ServiceResult SaveRep(User? user, int companyId, string? repName, string? repPhone, int? visitDay)
    {
        var name = (repName ?? string.Empty).Trim();
        var phone = (repPhone ?? string.Empty).Trim();
        var day = visitDay is null or VisitDays.None ? (int?)null : visitDay;

        if (name.Length > MaxNameLength)
        {
            return ServiceResult.Fail("The rep's name is too long - keep it under "
                                     + MaxNameLength + " letters.");
        }

        if (phone.Length > MaxPhoneLength)
        {
            return ServiceResult.Fail("The phone number is too long - keep it under "
                                     + MaxPhoneLength + " characters.");
        }

        if (phone.Any(char.IsLetter))
        {
            return ServiceResult.Fail("A phone number holds digits, spaces, + and - only.");
        }

        if (day is not null && !VisitDays.IsKnown(day))
        {
            return ServiceResult.Fail("Pick a visit day from the list, or leave it empty.");
        }

        if (name.Length == 0 && (phone.Length > 0 || day is not null))
        {
            return ServiceResult.Fail("Write the rep's name first - a phone or a day needs a person.");
        }

        try
        {
            return _db.Tx(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);
                var current = _db.QuerySingle<RepCompanyRow>(connection, @"
SELECT id AS id, name AS name, rep_name AS repName, rep_phone AS repPhone, visit_day AS visitDay
FROM companies WHERE id = @companyId AND active = 1;",
                    new { companyId });

                if (current is null)
                {
                    return ServiceResult.Fail("That company is not on the list any more.");
                }

                _db.Execute(connection, @"
UPDATE companies
SET rep_name = @name, rep_phone = @phone, visit_day = @day
WHERE id = @companyId;",
                    new
                    {
                        name = name.Length == 0 ? null : name,
                        phone = phone.Length == 0 ? null : phone,
                        day,
                        companyId
                    });

                _audit.Record(connection, reader, Modules.Products, "company_rep_update",
                    "companies", companyId.ToString(),
                    oldValue: DescribeRep(current), newValue: DescribeRep(name, phone, day),
                    details: current.Name);

                return ServiceResult.Success();
            });
        }
        catch (Exception exception)
        {
            _log.Error($"The rep of company {companyId} could not be saved.", exception);
            return ServiceResult.Fail("The rep could not be saved. Check current Products access and try again.");
        }
    }

    // ============================== several reps of one company (B3) ==============================

    /// <summary>
    /// Every active rep of every company, Monday first, then by company and name.
    ///
    /// This is the list the owner asked for (B3): one company may show here twice - the first rep
    /// on Monday every week, the second on Thursday every 2nd week - and each row carries its own
    /// schedule. Read access is the same as the single-rep page: current Products.
    /// </summary>
    public ServiceResult<List<CompanyRepRow>> ListCompanyReps(User? user)
    {
        try
        {
            using var connection = _db.Open();
            SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);

            var rows = _db.Query<CompanyRepRow>(connection, @"
SELECT r.id AS id, r.company_id AS companyId, c.name AS companyName, r.name AS repName,
       r.phone AS phone, r.visit_day AS visitDay, r.visit_weeks AS visitWeeks, r.note AS note
FROM company_reps r
JOIN companies c ON c.id = r.company_id
WHERE r.active = 1 AND c.active = 1
ORDER BY CASE WHEN r.visit_day IS NULL THEN 1 ELSE 0 END, r.visit_day,
         c.name COLLATE NOCASE, r.name COLLATE NOCASE, r.id;");

            return ServiceResult<List<CompanyRepRow>>.Success(rows);
        }
        catch (Exception exception)
        {
            _log.Error("The company reps could not be loaded.", exception);
            return ServiceResult<List<CompanyRepRow>>.Fail("The reps could not be loaded.");
        }
    }

    /// <summary>
    /// Writes one rep of one company: name, phone, day, how often, optional note. An empty name
    /// deactivates the rep instead of deleting him (the black box keeps him explainable, D-00b).
    /// Every rule - lengths, digits, known day, known frequency, a person before a schedule - is
    /// checked here, so the screen cannot invent its own.
    /// </summary>
    public ServiceResult<int> SaveCompanyRep(User? user, int companyId, string? name, string? phone,
        int? visitDay, int? visitWeeks, string? note)
    {
        var cleanName = (name ?? string.Empty).Trim();
        var cleanPhone = (phone ?? string.Empty).Trim();
        var cleanNote = (note ?? string.Empty).Trim();
        var day = visitDay is null or VisitDays.None ? (int?)null : visitDay;
        var weeks = visitWeeks is null or 0 ? (int?)null : visitWeeks;

        if (cleanName.Length > MaxNameLength)
        {
            return ServiceResult<int>.Fail("The rep's name is too long - keep it under " + MaxNameLength + " letters.");
        }

        if (cleanPhone.Length > MaxPhoneLength)
        {
            return ServiceResult<int>.Fail("The phone number is too long - keep it under " + MaxPhoneLength + " characters.");
        }

        if (cleanPhone.Any(char.IsLetter))
        {
            return ServiceResult<int>.Fail("A phone number holds digits, spaces, + and - only.");
        }

        if (!VisitDays.IsKnown(day))
        {
            return ServiceResult<int>.Fail("Pick a visit day from the list, or leave it empty.");
        }

        if (!RepWeeks.IsKnown(weeks))
        {
            return ServiceResult<int>.Fail("Pick how often he visits (every week / 2nd / 3rd), or leave it empty.");
        }

        if (cleanNote.Length > MaxNameLength * 3)
        {
            return ServiceResult<int>.Fail("The note is too long - keep it under " + MaxNameLength * 3 + " letters.");
        }

        if (cleanName.Length == 0 && (cleanPhone.Length > 0 || day is not null || weeks is not null))
        {
            return ServiceResult<int>.Fail("Write the rep's name first - a phone or a schedule needs a person.");
        }

        try
        {
            return _db.Tx(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);

                var company = _db.Scalar(connection,
                    "SELECT name FROM companies WHERE id = @companyId AND active = 1;", new { companyId })?.ToString();

                if (company is null)
                {
                    return ServiceResult<int>.Fail("That company is not on the list any more.");
                }

                // Two people of the same company are two rows; the same person saved twice is one
                // row (matched by name, case-blind) - so a double click cannot invent a twin.
                var existing = _db.QuerySingle<CompanyRepRow>(connection, @"
SELECT id AS id, company_id AS companyId, '' AS companyName, name AS name, phone AS phone,
       visit_day AS visitDay, visit_weeks AS visitWeeks, note AS note
FROM company_reps
WHERE company_id = @companyId AND active = 1 AND name = @name COLLATE NOCASE
ORDER BY id LIMIT 1;", new { companyId, name = cleanName });

                if (cleanName.Length == 0)
                {
                    // Clearing: deactivate every active rep of this company, one audit line each.
                    var leaving = _db.Query<CompanyRepRow>(connection, @"
SELECT id AS id, company_id AS companyId, '' AS companyName, name AS name, phone AS phone,
       visit_day AS visitDay, visit_weeks AS visitWeeks, note AS note
FROM company_reps WHERE company_id = @companyId AND active = 1;", new { companyId });

                    foreach (var rep in leaving)
                    {
                        _db.Execute(connection,
                            "UPDATE company_reps SET active = 0 WHERE id = @id;", new { id = rep.Id });
                        _audit.Record(connection, reader, Modules.Products, "company_rep_remove",
                            "company_reps", rep.Id.ToString(),
                            oldValue: rep.FullLabel, newValue: company,
                            details: "deactivated, not deleted");
                    }

                    return leaving.Count == 0
                        ? ServiceResult<int>.Fail("This company has no second rep on the list yet.")
                        : ServiceResult<int>.Success(leaving[0].Id);
                }

                long id;
                if (existing is null)
                {
                    _db.Execute(connection, @"
INSERT INTO company_reps(company_id, name, phone, visit_day, visit_weeks, note, active)
VALUES(@companyId, @name, @phone, @day, @weeks, @note, 1);",
                        new
                        {
                            companyId,
                            name = cleanName,
                            phone = cleanPhone.Length == 0 ? (string?)null : cleanPhone,
                            day,
                            weeks,
                            note = cleanNote.Length == 0 ? (string?)null : cleanNote
                        });

                    id = Convert.ToInt32(_db.Scalar(connection,
                        "SELECT id FROM company_reps WHERE rowid = last_insert_rowid();") ?? 0);

                    // The old single-rep form wrote one line whether the rep was new or replaced,
                    // so the black box could always answer "who was written and when". A created rep
                    // keeps that promise: one line, old value "no rep yet".
                    _audit.Record(connection, reader, Modules.Products, "company_rep_update",
                        "company_reps", id.ToString(),
                        oldValue: "no rep yet",
                        newValue: company + " · " + cleanName + " (" + VisitDays.Label(day) + " · " + RepWeeks.Label(weeks) + ")",
                        details: company);
                }
                else
                {
                    id = existing.Id;
                    _db.Execute(connection, @"
UPDATE company_reps
SET name = @name, phone = @phone, visit_day = @day, visit_weeks = @weeks, note = @note
WHERE id = @id;",
                        new
                        {
                            name = cleanName,
                            phone = cleanPhone.Length == 0 ? (string?)null : cleanPhone,
                            day,
                            weeks,
                            note = cleanNote.Length == 0 ? (string?)null : cleanNote,
                            id
                        });

                    _audit.Record(connection, reader, Modules.Products, "company_rep_update",
                        "company_reps", id.ToString(),
                        oldValue: existing.FullLabel,
                        newValue: company + " · " + cleanName + " (" + VisitDays.Label(day) + " · " + RepWeeks.Label(weeks) + ")",
                        details: company);
                }

                return ServiceResult<int>.Success((int)id);
            });
        }
        catch (Exception exception)
        {
            _log.Error($"The reps of company {companyId} could not be saved.", exception);
            return ServiceResult<int>.Fail("The rep could not be saved. Check current Products access and try again.");
        }
    }

    /// <summary>
    /// Removes one rep from the list by deactivating him (never deleting): the old line stays in the
    /// black box, and re-adding the same person later simply writes a fresh row.
    /// </summary>
    public ServiceResult RemoveCompanyRep(User? user, int repId)
    {
        try
        {
            return _db.Tx(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);

                var rep = _db.QuerySingle<CompanyRepRow>(connection, @"
SELECT r.id AS id, r.company_id AS companyId, c.name AS companyName, r.name AS repName, r.phone AS phone,
       r.visit_day AS visitDay, r.visit_weeks AS visitWeeks, r.note AS note
FROM company_reps r JOIN companies c ON c.id = r.company_id
WHERE r.id = @repId AND r.active = 1;", new { repId });

                if (rep is null)
                {
                    return ServiceResult.Fail("That rep is no longer on the list.");
                }

                _db.Execute(connection, "UPDATE company_reps SET active = 0 WHERE id = @repId;", new { repId });

                _audit.Record(connection, reader, Modules.Products, "company_rep_remove",
                    "company_reps", repId.ToString(),
                    oldValue: rep.FullLabel, newValue: rep.CompanyName,
                    details: "deactivated, not deleted");

                return ServiceResult.Success();
            });
        }
        catch (Exception exception)
        {
            _log.Error($"Rep {repId} could not be removed.", exception);
            return ServiceResult.Fail("The rep could not be removed. Check current Products access and try again.");
        }
    }

    // ============================== same-day warning (point B) ==============================

    /// <summary>
    /// The owner's point B warning in one place: "both have the same day". Two reps of one company
    /// really may share a day - it is allowed - but the sheet says so beside the second line, named,
    /// so nobody has to read the week twice to notice.
    ///
    /// A rep's own line is not counted (the same person re-saved stays one row, see SaveCompanyRep);
    /// only OTHER live reps of the same company on the same day are named.
    /// </summary>
    public static string SameDayWarningForRep(IEnumerable<CompanyRepRow> companyReps, CompanyRepRow line)
    {
        if (line.VisitDay is null or VisitDays.None) return string.Empty;

        var others = companyReps
            .Where(row => row.CompanyId == line.CompanyId)
            .Where(row => row.Id != line.Id)
            .Where(row => row.VisitDay == line.VisitDay)
            .Select(row => row.Name);

        return SameDayWords.ForRep(line.VisitDay, others);
    }

    /// <summary>The same sentence for the doctors' sheet of one company (they share one day too).</summary>
    public static string SameDayWarningForDoctor(IEnumerable<CompanyDoctorRow> sheets, CompanyDoctorRow line)
    {
        if (line.VisitDay is null or VisitDays.None) return string.Empty;

        var others = sheets
            .Where(row => row.CompanyId == line.CompanyId)
            .Where(row => row.DoctorId != line.DoctorId)
            .Where(row => row.VisitDay == line.VisitDay)
            .Select(row => row.Name);

        return SameDayWords.ForDoctor(line.VisitDay, others);
    }

    // ============================== doctors on a company's sheet (point B) ==============================

    /// <summary>
    /// Every doctor written on a company's sheet, Monday first, then by name.
    ///
    /// The owner asked (point B) that the companies tab carry its own doctors section beside its
    /// reps section. A doctor is a customer with category 'doctor' (migration 023) - this only adds
    /// WHICH company's medicines he writes; the Doctors page itself is untouched.
    /// </summary>
    public ServiceResult<List<CompanyDoctorRow>> ListCompanyDoctors(User? user, int companyId)
    {
        try
        {
            using var connection = _db.Open();
            SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);

            if (Convert.ToInt32(_db.Scalar(connection,
                    "SELECT COUNT(1) FROM companies WHERE id = @companyId AND active = 1;",
                    new { companyId }) ?? 0) == 0)
            {
                return ServiceResult<List<CompanyDoctorRow>>.Fail("That company is not on the list any more.");
            }

            var rows = _db.Query<CompanyDoctorRow>(connection, @"
SELECT l.id AS id, l.company_id AS companyId, c.name AS companyName, l.doctor_id AS doctorId,
       cu.name AS name, cu.phone AS phone, l.visit_day AS visitDay, l.note AS note
FROM company_doctors l
JOIN companies c ON c.id = l.company_id
JOIN customers cu ON cu.id = l.doctor_id AND cu.active = 1
WHERE l.active = 1 AND cu.category = 'doctor' AND l.company_id = @companyId
ORDER BY CASE WHEN l.visit_day IS NULL THEN 1 ELSE 0 END, l.visit_day,
         cu.name COLLATE NOCASE, l.id;", new { companyId });

            return ServiceResult<List<CompanyDoctorRow>>.Success(rows);
        }
        catch (Exception exception)
        {
            _log.Error($"The doctors of company {companyId} could not be loaded.", exception);
            return ServiceResult<List<CompanyDoctorRow>>.Fail("The company's doctors could not be loaded.");
        }
    }

    /// <summary>
    /// Puts one doctor on one company's sheet (owner's point B): which of that company's medicines
    /// he writes, on which day he is visited, and an optional note.
    ///
    /// The rules, all checked here so no screen invents its own:
    ///   • the patient must already exist as a customer whose category is 'doctor' - a bill needs a
    ///     real customer, and inventing a second kind of doctor here is how two lists disagree;
    ///   • a doctor written twice on one sheet is ONE line (matched case-blind on his name), so a
    ///     double click cannot make a twin;
    ///   • the same day as another rep or doctor of the company is ALLOWED and said out loud.
    /// </summary>
    public ServiceResult<int> SaveCompanyDoctor(User? user, int companyId, int doctorId, int? visitDay, string? note)
    {
        var day = visitDay is null or VisitDays.None ? (int?)null : visitDay;
        var cleanNote = (note ?? string.Empty).Trim();

        if (doctorId <= 0)
        {
            return ServiceResult<int>.Fail("Pick a doctor from the list first.");
        }

        if (!VisitDays.IsKnown(day))
        {
            return ServiceResult<int>.Fail("Pick a visit day from the list, or leave it empty.");
        }

        if (cleanNote.Length > MaxNameLength * 3)
        {
            return ServiceResult<int>.Fail("The note is too long - keep it under " + MaxNameLength * 3 + " letters.");
        }

        try
        {
            return _db.Tx(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);

                var company = _db.Scalar(connection,
                    "SELECT name FROM companies WHERE id = @companyId AND active = 1;", new { companyId })?.ToString();

                if (company is null)
                {
                    return ServiceResult<int>.Fail("That company is not on the list any more.");
                }

                var doctorName = _db.Scalar(connection, @"
SELECT name FROM customers WHERE id = @doctorId AND active = 1 AND category = 'doctor';",
                    new { doctorId })?.ToString();

                if (doctorName is null)
                {
                    return ServiceResult<int>.Fail(
                        "That person is not a doctor on the customer list any more. Make him a Doctor on the Customers page first.");
                }

                var existing = _db.QuerySingle<int?>(connection, @"
SELECT id FROM company_doctors
WHERE company_id = @companyId AND active = 1 AND doctor_id = @doctorId
ORDER BY id LIMIT 1;", new { companyId, doctorId });

                long id;
                if (existing is int rowId and > 0)
                {
                    id = rowId;
                    _db.Execute(connection, @"
UPDATE company_doctors SET visit_day = @day, note = @note WHERE id = @id;",
                        new { day, note = cleanNote.Length == 0 ? (string?)null : cleanNote, id });

                    _audit.Record(connection, reader, Modules.Products, "company_doctor_update",
                        "company_doctors", id.ToString(),
                        oldValue: company + " · " + doctorName,
                        newValue: company + " · " + doctorName + " (" + VisitDays.Label(day) + ")",
                        details: company);
                }
                else
                {
                    _db.Execute(connection, @"
INSERT INTO company_doctors(company_id, doctor_id, visit_day, note, active)
VALUES(@companyId, @doctorId, @day, @note, 1);",
                        new
                        {
                            companyId,
                            doctorId,
                            day,
                            note = cleanNote.Length == 0 ? (string?)null : cleanNote
                        });

                    id = Convert.ToInt32(_db.Scalar(connection,
                        "SELECT id FROM company_doctors WHERE rowid = last_insert_rowid();") ?? 0);

                    _audit.Record(connection, reader, Modules.Products, "company_doctor_update",
                        "company_doctors", id.ToString(),
                        oldValue: "not on this sheet",
                        newValue: company + " · " + doctorName + " (" + VisitDays.Label(day) + ")",
                        details: company);
                }

                return ServiceResult<int>.Success((int)id);
            });
        }
        catch (Exception exception)
        {
            _log.Error($"Doctor {doctorId} could not be written on company {companyId}'s sheet.", exception);
            return ServiceResult<int>.Fail("The doctor could not be saved on this sheet. Check current Products access and try again.");
        }
    }

    /// <summary>
    /// Takes one doctor off one company's sheet by deactivating the line - never deleting it, and
    /// never touching the doctor himself (he stays a customer, keeps his phone and his bills).
    /// </summary>
    public ServiceResult RemoveCompanyDoctor(User? user, int lineId)
    {
        try
        {
            return _db.Tx(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);

                // The line id is selected by the service from this file's own list of tables, so the
                // string is safe; the value stays a parameter.
                var line = _db.QuerySingle<CompanyDoctorRow>(connection, @"
SELECT l.id AS id, l.company_id AS companyId, c.name AS companyName, l.doctor_id AS doctorId,
       cu.name AS name, cu.phone AS phone, l.visit_day AS visitDay, l.note AS note
FROM company_doctors l
JOIN companies c ON c.id = l.company_id
JOIN customers cu ON cu.id = l.doctor_id
WHERE l.id = @lineId AND l.active = 1;", new { lineId });

                if (line is null)
                {
                    return ServiceResult.Fail("That doctor is no longer on this sheet.");
                }

                _db.Execute(connection, "UPDATE company_doctors SET active = 0 WHERE id = @lineId;", new { lineId });

                _audit.Record(connection, reader, Modules.Products, "company_doctor_remove",
                    "company_doctors", lineId.ToString(),
                    oldValue: line.CompanyName + " · " + line.Name, newValue: line.CompanyName,
                    details: "taken off the sheet, the doctor himself is untouched");

                return ServiceResult.Success();
            });
        }
        catch (Exception exception)
        {
            _log.Error($"Sheet line {lineId} could not be removed.", exception);
            return ServiceResult.Fail("The doctor could not be taken off this sheet. Check current Products access and try again.");
        }
    }

    // ============================== the doctors ==============================

    /// <summary>
    /// Every doctor (a customer whose category is 'doctor') with the bills sold on his prescription
    /// and what those bills earned. A doctor with no bills is still listed - he is on the panel.
    /// </summary>
    public ServiceResult<List<DoctorRow>> ListDoctors(User? user)
    {
        try
        {
            using var connection = _db.Open();
            var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);
            var rows = _db.Query<DoctorRow>(connection, DoctorSql);

            MaskProfit(rows, ProfitPolicy.CanSee(_permissions, _settings, reader));

            return ServiceResult<List<DoctorRow>>.Success(rows);
        }
        catch (Exception exception)
        {
            _log.Error("The doctors could not be loaded.", exception);
            return ServiceResult<List<DoctorRow>>.Fail("The doctors could not be loaded.");
        }
    }

    /// <summary>
    /// Lifetime profit per customer (Spec 17.5): current Customers + independent Profit/main.
    /// Rank alone is not a profit grant (D-110).
    /// </summary>
    public ServiceResult<List<CustomerProfitRow>> ListCustomerProfit(User? user)
    {
        try
        {
            using var connection = _db.Open();
            var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);
            if (!ProfitPolicy.CanSee(_permissions, _settings, reader))
                throw new ValidationException("View Profit and the main financial switch are required for customer profit.");
            var rows = _db.Query<CustomerProfitRow>(connection, CustomerProfitSql);

            foreach (var row in rows)
            {
                row.ProfitKnown = true;
            }

            return ServiceResult<List<CustomerProfitRow>>.Success(rows);
        }
        catch (Exception exception)
        {
            _log.Error("The lifetime profit per customer could not be loaded.", exception);
            return ServiceResult<List<CustomerProfitRow>>.Fail(
                "The lifetime profit could not be loaded. Check current Customers and Profit access and try again.");
        }
    }

    // ============================== the SQL ==============================

    /// <summary>
    /// Bills by doctor, with three separate aggregates: SUM over a join of bills and items would
    /// multiply every line by every other line. `paid|partial|credit` is the same filter the report
    /// uses - a held or voided bill is not a sale.
    /// </summary>
    private const string DoctorSql = @"
WITH prescribed AS (
    SELECT s.doctor_id AS doctorId,
           COUNT(1) AS bills,
           IFNULL(SUM(s.total_paisa), 0) AS sales,
           MAX(s.date) AS lastBill
    FROM sales s
    WHERE s.status IN ('paid','partial','credit') AND s.doctor_id IS NOT NULL
    GROUP BY s.doctor_id
),
cost AS (
    SELECT s.doctor_id AS doctorId,
           CAST(IFNULL(SUM(si.qty_base * si.cost_paisa_at_sale), 0) AS INTEGER) AS cost
    FROM sales s
    JOIN sale_items si ON si.sale_id = s.id
    WHERE s.status IN ('paid','partial','credit') AND s.doctor_id IS NOT NULL
    GROUP BY s.doctor_id
),
came AS (
    SELECT s.doctor_id AS doctorId,
           IFNULL(SUM(r.refund_paisa), 0) AS refunds,
           CAST(IFNULL(SUM(CASE WHEN r.restock = 1 THEN r.qty_base * si.cost_paisa_at_sale ELSE 0 END), 0) AS INTEGER) AS restock
    FROM sale_returns r
    JOIN sale_items si ON si.id = r.sale_item_id
    JOIN sales s ON s.id = si.sale_id
    WHERE s.doctor_id IS NOT NULL
    GROUP BY s.doctor_id
)
SELECT c.id AS doctorId, c.name AS name, c.phone AS phone,
       IFNULL(p.bills, 0) AS bills,
       CAST(IFNULL(p.sales, 0) AS INTEGER) AS salesPaisa,
       CAST(IFNULL(p.sales, 0) - IFNULL(k.cost, 0) - IFNULL(m.refunds, 0) + IFNULL(m.restock, 0) AS INTEGER) AS profitPaisa,
       p.lastBill AS lastBill
FROM customers c
LEFT JOIN prescribed p ON p.doctorId = c.id
LEFT JOIN cost k ON k.doctorId = c.id
LEFT JOIN came m ON m.doctorId = c.id
WHERE c.active = 1 AND LOWER(IFNULL(c.category, '')) = 'doctor'
ORDER BY IFNULL(p.sales, 0) DESC, c.name COLLATE NOCASE;";

    /// <summary>Lifetime profit per customer - the same three aggregates, keyed on the buyer.</summary>
    private const string CustomerProfitSql = @"
WITH bought AS (
    SELECT s.customer_id AS customerId,
           COUNT(1) AS bills,
           IFNULL(SUM(s.total_paisa), 0) AS sales,
           MAX(s.date) AS lastBill
    FROM sales s
    WHERE s.status IN ('paid','partial','credit') AND s.customer_id IS NOT NULL
    GROUP BY s.customer_id
),
cost AS (
    SELECT s.customer_id AS customerId,
           CAST(IFNULL(SUM(si.qty_base * si.cost_paisa_at_sale), 0) AS INTEGER) AS cost
    FROM sales s
    JOIN sale_items si ON si.sale_id = s.id
    WHERE s.status IN ('paid','partial','credit') AND s.customer_id IS NOT NULL
    GROUP BY s.customer_id
),
came AS (
    SELECT s.customer_id AS customerId,
           IFNULL(SUM(r.refund_paisa), 0) AS refunds,
           CAST(IFNULL(SUM(CASE WHEN r.restock = 1 THEN r.qty_base * si.cost_paisa_at_sale ELSE 0 END), 0) AS INTEGER) AS restock
    FROM sale_returns r
    JOIN sale_items si ON si.id = r.sale_item_id
    JOIN sales s ON s.id = si.sale_id
    WHERE s.customer_id IS NOT NULL
    GROUP BY s.customer_id
)
SELECT c.id AS customerId, c.name AS name, c.phone AS phone, c.category AS category,
       b.bills AS bills,
       CAST(IFNULL(b.sales, 0) AS INTEGER) AS salesPaisa,
       CAST(IFNULL(b.sales, 0) - IFNULL(k.cost, 0) - IFNULL(m.refunds, 0) + IFNULL(m.restock, 0) AS INTEGER) AS profitPaisa,
       b.lastBill AS lastBill
FROM customers c
JOIN bought b ON b.customerId = c.id
LEFT JOIN cost k ON k.customerId = c.id
LEFT JOIN came m ON m.customerId = c.id
WHERE c.active = 1
ORDER BY profitPaisa DESC, c.name COLLATE NOCASE;";

    // ============================== helpers ==============================

    /// <summary>
    /// "Imran · 0300-1234567 · Monday". The audit keeps a readable line, not a JSON blob, so the
    /// owner can see in the black box what the old rep was after the agency changed.
    /// </summary>
    private static string DescribeRep(RepCompanyRow row) =>
        DescribeRep(row.RepName ?? string.Empty, row.RepPhone ?? string.Empty, row.VisitDay);

    private static string DescribeRep(string name, string? phone, int? day) =>
        name.Length == 0
            ? "(no rep)"
            : name + " · " + (string.IsNullOrWhiteSpace(phone) ? "-" : phone!.Trim())
              + " · " + VisitDays.Label(day);

    private static void MaskProfit(List<DoctorRow> rows, bool canSeeProfit)
    {
        if (canSeeProfit)
        {
            return;
        }

        foreach (var row in rows)
        {
            row.ProfitPaisa = 0;
            row.ProfitKnown = false;
        }
    }
}
