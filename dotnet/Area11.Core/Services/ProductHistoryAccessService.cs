using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

public sealed record ProductHistoryAccess(bool CanSeeCost, bool CanSeeProfit);

/// <summary>Fresh bounded screen-access proof, without repeatedly loading a product's lifetime rows.</summary>
public sealed class ProductHistoryAccessService
{
    private readonly Database _db;
    private readonly PermissionService _permissions;
    private readonly SettingsService _settings;

    public ProductHistoryAccessService(Database db, PermissionService permissions, SettingsService settings)
    {
        _db = db;
        _permissions = permissions;
        _settings = settings;
    }

    public ServiceResult<ProductHistoryAccess> Read(User? user)
    {
        try
        {
            using var connection = _db.Open();
            var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);
            return ServiceResult<ProductHistoryAccess>.Success(new(
                CostPolicy.CanSee(_permissions, _settings, reader),
                ProfitPolicy.CanSee(_permissions, _settings, reader)));
        }
        catch (Exception)
        {
            return ServiceResult<ProductHistoryAccess>.Fail("History access could not be verified. Check your login, permissions and connection.");
        }
    }
}
