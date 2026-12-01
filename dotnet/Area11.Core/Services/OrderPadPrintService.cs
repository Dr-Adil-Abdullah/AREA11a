using System.Text.Json;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>Only the user's quantity/identity intent crosses the modal printer dialog.
/// Product/supplier names and pack definitions are verified afresh; no money or posting here.</summary>
public sealed record OrderPadPrintSelection(int ProductId, double Quantity, string BaseUnit,
    int BoxStrips, int StripTablets, int? SupplierId);

public sealed class OrderPadPrintService
{
    private readonly Database _db;
    private readonly PermissionService _permissions;
    private readonly ReorderService _reorder;

    public OrderPadPrintService(Database db, PermissionService permissions, ReorderService reorder)
    {
        _db = db;
        _permissions = permissions;
        _reorder = reorder;
    }

    public ServiceResult<ReceiptDocument> Build(User? user, IReadOnlyList<OrderPadPrintSelection> selection)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Reorder);
                if (selection.Count == 0 || selection.Any(line => line.ProductId <= 0
                    || !double.IsFinite(line.Quantity) || line.Quantity <= 0)
                    || selection.Select(line => line.ProductId).Distinct().Count() != selection.Count)
                    return ServiceResult<ReceiptDocument>.Fail("Pick distinct medicines with valid positive quantities.");
                if (selection.Select(line => line.SupplierId).Distinct().Count() != 1)
                    return ServiceResult<ReceiptDocument>.Fail("One order, one supplier. Review the selected medicines.");
                var enabled = _db.QuerySingle<string>(connection, "SELECT value FROM settings WHERE key='reorder.enabled';");
                if (enabled is not null && !JsonSerializer.Deserialize<bool>(enabled))
                    return ServiceResult<ReceiptDocument>.Fail("The reorder pad is switched off.");

                var rows = _db.Query<CurrentRow>(connection, @"
SELECT p.id AS productId, p.name, p.generic, c.name AS company, p.base_unit AS baseUnit,
       p.box_strips AS boxStrips, p.strip_tablets AS stripTablets,
       s.id AS supplierId, s.name AS supplierName
FROM products p
LEFT JOIN companies c ON c.id=p.company_id
LEFT JOIN suppliers s ON s.id=(SELECT pu.supplier_id FROM purchase_items pi
    JOIN purchases pu ON pu.id=pi.purchase_id
    WHERE pi.product_id=p.id AND pu.supplier_id IS NOT NULL
    ORDER BY pu.date DESC,pu.id DESC,pi.id DESC LIMIT 1)
WHERE p.active=1 AND p.id IN (SELECT CAST(value AS INTEGER) FROM json_each(@idsJson));",
                    new { idsJson = JsonSerializer.Serialize(selection.Select(line => line.ProductId)) })
                    .ToDictionary(row => row.ProductId);
                var lines = new List<ReorderLine>();
                foreach (var wanted in selection)
                {
                    if (!rows.TryGetValue(wanted.ProductId, out var current)
                        || current.BaseUnit != wanted.BaseUnit || current.BoxStrips != wanted.BoxStrips
                        || current.StripTablets != wanted.StripTablets || current.SupplierId != wanted.SupplierId)
                        return ServiceResult<ReceiptDocument>.Fail("A selected medicine, pack or supplier changed. Refresh and review the order; nothing was printed.");
                    lines.Add(new ReorderLine
                    {
                        Name = current.Name, Generic = current.Generic, Company = current.Company,
                        BaseUnit = current.BaseUnit, BoxStrips = current.BoxStrips, StripTablets = current.StripTablets,
                        Quantity = wanted.Quantity
                    });
                }
                return _reorder.BuildPadDocument(lines, rows[selection[0].ProductId].SupplierName);
            });
        }
        catch (Exception)
        {
            return ServiceResult<ReceiptDocument>.Fail("The current order pad could not be verified. Refresh and review before printing.");
        }
    }

    private sealed class CurrentRow
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Generic { get; set; }
        public string? Company { get; set; }
        public string BaseUnit { get; set; } = string.Empty;
        public int BoxStrips { get; set; }
        public int StripTablets { get; set; }
        public int? SupplierId { get; set; }
        public string? SupplierName { get; set; }
    }
}
