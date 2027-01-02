using Area11.Core.Utils;
using System.Globalization;

namespace Area11.Desktop;

/// <summary>
/// Explicit synthetic fixture for the one-shot TEST DATA launcher. This class is never called by a
/// normal shop start. It uses the migrated test database only; no real shop file or service is read.
/// </summary>
internal static class TestDataFixture
{
    public static void Seed(AppServices services)
    {
        if (!TestDataRuntime.IsActive)
            throw new InvalidOperationException("The synthetic fixture requires TEST DATA mode.");

        services.Database.Tx(connection =>
        {
            var products = Convert.ToInt64(services.Database.Scalar(connection, "SELECT COUNT(1) FROM products;") ?? 0L);
            var cabinets = Convert.ToInt64(services.Database.Scalar(connection, "SELECT COUNT(1) FROM physical_audit_cabinets;") ?? 0L);
            if (products != 0 || cabinets != 0)
                throw new InvalidOperationException("The synthetic fixture needs a fresh, empty test database.");

            var at = Clock.Now();
            var expiry = DateTime.ParseExact(Clock.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture)
                .AddYears(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var expiryMonth = expiry[..7];
            const string name = "SYNTHETIC TEST Medicine";
            const string batch = "TEST-B1";
            const long cost = 20000;
            const long retail = 30000;
            const double quantity = 100;

            services.Database.Execute(connection, @"
INSERT INTO products(name, base_unit, box_strips, strip_tablets, cost_paisa, retail_paisa,
                     vip_paisa, doctor_paisa, reorder_level, active, created_at, updated_at)
VALUES(@name, 'tablet', 2, 10, @cost, @retail, 0, 0, 10, 1, @at, @at);",
                new { name, cost, retail, at });
            var productId = (int)services.Database.NextId(connection);
            services.Database.Execute(connection, @"
INSERT INTO batches(product_id, batch_no, expiry_date, expiry_ym, qty_base, cost_paisa, retail_paisa,
                    is_sample, active, created_at)
VALUES(@productId, @batch, @expiry, @expiryMonth, @quantity, @cost, @retail, 0, 1, @at);",
                new { productId, batch, expiry, expiryMonth, quantity, cost, retail, at });

            services.Database.Execute(connection, @"
INSERT INTO physical_audit_cabinets(name,sort_order,active,created_at,updated_at)
VALUES('TEST Cabinet',0,1,@at,@at);", new { at });
            var cabinetId = (int)services.Database.NextId(connection);
            var firstRowId = 0;
            for (var number = 1; number <= 2; number++)
            {
                services.Database.Execute(connection,
                    "INSERT INTO physical_audit_rows(cabinet_id,row_number,custom_name,active,sort_order) VALUES(@cabinetId,@number,@name,1,@number);",
                    new { cabinetId, number, name = number == 1 ? "A" : "B" });
                var id = (int)services.Database.NextId(connection);
                if (number == 1) firstRowId = id;
            }

            var firstColumnId = 0;
            for (var number = 1; number <= 2; number++)
            {
                services.Database.Execute(connection,
                    "INSERT INTO physical_audit_columns(cabinet_id,column_number,custom_name,active,sort_order) VALUES(@cabinetId,@number,@name,1,@number);",
                    new { cabinetId, number, name = number == 1 ? "01" : "02" });
                var id = (int)services.Database.NextId(connection);
                if (number == 1) firstColumnId = id;
            }

            // One persistent blank bin makes the stable-ID/rename workflow visible immediately;
            // the other cells remain transient until the owner prepares them.
            services.Database.Execute(connection,
                "INSERT INTO physical_audit_bins(cabinet_id,row_id,column_id) VALUES(@cabinetId,@rowId,@columnId);",
                new { cabinetId, rowId = firstRowId, columnId = firstColumnId });
        });
    }
}
