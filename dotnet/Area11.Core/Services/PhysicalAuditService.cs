using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

/// <summary>
/// Physical shelf audit: owner-defined cabinets and bins, batch locations, counted quantities,
/// immutable run snapshots, history and reports. It never changes batches.qty_base; bin relocation
/// only moves quantity between Unassigned and the selected bin and never applies a stock-take.
/// </summary>
public sealed partial class PhysicalAuditService
{
    private const double QuantityTolerance = 0.0005d;
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;

    public PhysicalAuditService(
        Database db,
        AuditService audit,
        SettingsService settings,
        PermissionService permissions,
        LogService log)
    {
        _db = db;
        _audit = audit;
        _settings = settings;
        _permissions = permissions;
        _log = log;
    }

    private User ReadUser(SqliteConnection connection, User? user) =>
        SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake, Modules.LocationManage);

    private User WriteUser(SqliteConnection connection, User? user)
    {
        _db.RequireWriteTransaction(connection);
        return SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
    }

    private static User OwnerOnly(User? user)
    {
        if (user is null || !user.IsOwner || !user.Active)
            throw new ValidationException("Only the owner can change the physical audit layout.");
        return user;
    }

    private static string DateText(string? value)
    {
        var clean = (value ?? string.Empty).Trim();
        if (clean.Length == 0) return Clock.Today();
        if (DateTime.TryParseExact(clean.Length >= 10 ? clean[..10] : clean, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        throw new ValidationException("Write a real date in YYYY-MM-DD format.");
    }

    private static DateTime Day(string value) =>
        DateTime.ParseExact(value.Length >= 10 ? value[..10] : value, "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None);

    private ExpiryLevels ExpiryBands => _settings.ExpiryBands;

    private void Classify(PhysicalAuditItem item, string asOfDate)
    {
        item.Issues.Clear();
        var today = Day(asOfDate);
        if (DateTime.TryParseExact(item.ExpiryDate?.Trim() ?? string.Empty, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiry))
        {
            if (expiry < today)
            {
                item.Issues.Add("Expired");
            }
            else if (expiry <= today.AddDays(ExpiryBands.Level3Days))
            {
                item.Issues.Add("Near Expiry");
            }
        }

        if (item.CountedQtyBase is null)
        {
            item.VarianceQtyBase = null;
            item.Issues.Add("Pending");
            return;
        }

        if (!double.IsFinite(item.CountedQtyBase.Value) || item.CountedQtyBase.Value < 0)
            throw new ValidationException(item.ProductName + ": a physical count must be zero or more.");
        var variance = item.CountedQtyBase.Value - item.BookQtyBase;
        item.VarianceQtyBase = variance;
        if (variance < -QuantityTolerance) item.Issues.Add("Shortage");
        else if (variance > QuantityTolerance) item.Issues.Add("Excess");
    }

    private static int PageNumber(int page) => page < 1 ? 1 : page;

    private static int PageSize(int pageSize)
    {
        if (pageSize < 1 || pageSize > 1000)
            throw new ValidationException("Choose a page size from 1 to 1000 lines.");
        return pageSize;
    }

    private static string OptionalDate(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : DateText(value);

    private static string CleanText(string? value, int maximum = 200)
    {
        var clean = (value ?? string.Empty).Trim();
        if (clean.Length > maximum) throw new ValidationException("Text is longer than " + maximum + " characters.");
        return clean.Length == 0 ? string.Empty : clean;
    }

    private static ServiceResult<T> ReadFailure<T>(LogService log, string action, Exception exception)
    {
        if (exception is ValidationException validation) return ServiceResult<T>.Fail(validation.Message);
        log.Error(action, exception);
        return ServiceResult<T>.Fail("The physical audit could not be read. Refresh and try again.");
    }

    private static ServiceResult WriteFailure(LogService log, string action, Exception exception)
    {
        if (exception is ValidationException validation) return ServiceResult.Fail(validation.Message);
        log.Error(action, exception);
        return ServiceResult.Fail("The physical audit change was not confirmed. Check history before retrying.");
    }

    private static ServiceResult<T> WriteFailure<T>(LogService log, string action, Exception exception)
    {
        if (exception is ValidationException validation) return ServiceResult<T>.Fail(validation.Message);
        log.Error(action, exception);
        return ServiceResult<T>.Fail("The physical audit change was not confirmed. Check history before retrying.");
    }
}
