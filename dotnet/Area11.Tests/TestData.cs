using System.IO;
using System.Linq;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Tests;

/// <summary>
/// Shared test data: one medicine with one batch, a customer, and the services wired exactly as
/// AppServices wires them. Keeping it here means a change in a service constructor breaks in one
/// place instead of in every test file.
/// </summary>
internal static class TestData
{
    public static void FundWallet(TestDatabase t, long paisa, string tag = OnlineLedgerService.Bank)
    {
        var result = t.Database.Tx(c => new OnlineLedgerService(t.Database, t.Audit, t.Log).Write(c, Owner,
            new OnlineLedgerService.Line { Tag = tag, Direction = "opening", Cause = "opening", AmountPaisa = paisa }));
        Xunit.Assert.True(result.Ok, result.Error);
    }

    public static readonly User Owner = new() { Id = 1, Name = "Owner", Role = "owner" };

    /// <summary>
    /// Minimal byte sequences that pass the photo integrity gate (magic bytes + end marker). They are
    /// not decodable pictures - they exist so service tests can walk the Add path the same way a real
    /// photo does. An explicit text payload means "not a picture on purpose".
    /// </summary>
    public static byte[] MinimalImageBytes(string extension)
    {
        switch (extension.ToLowerInvariant())
        {
            case ".jpg":
            case ".jpeg":
                return new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0xFF, 0xD9 };
            case ".png":
                return new byte[]
                {
                    0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, // signature
                    0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, // IHDR length+type
                    0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, // 1x1 RGBA
                    0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 // IEND + CRC
                };
            case ".gif":
                return new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0x01, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x3B };
            case ".bmp":
                return new byte[] { 0x42, 0x4D }
                    .Concat(BitConverter.GetBytes((uint)26))
                    .Concat(new byte[20])
                    .ToArray();
            default:
                return System.Text.Encoding.ASCII.GetBytes("not a picture");
        }
    }

    /// <summary>
    /// The name the seed gives the owner-role account (SeedService + migration 033). Tests that read
    /// a name back through the users table (shifts, expenses, stock history, alerts, shift report)
    /// must expect THIS, not the fixture above: the fixture is only the actor passed in, while those
    /// services resolve the stored name by id.
    /// </summary>
    public const string SeedOwnerName = "admin";

    /// <summary>
    /// Roman point 1: the seeded owner's own password. The drawer proof checks the RECEIVER's
    /// secret, so a test that hands the drawer to the owner as well as to staff needs this one -
    /// and a test that must fail with "not the giver's password" uses it deliberately.
    /// </summary>
    public const string OwnerSecret = "area11";

    // Keep the shared fixture outside every time-dependent alert window. A fixed 2027 date
    // eventually enters the supplier-return window (and, on the CI date used by this run, was
    // exactly 180 days away), creating unrelated alerts in clean-stock tests.
    public const string DefaultExpiryDate = "2099-12-31";
    public const string DefaultExpiryMonth = "2099-12";

    /// <summary>Adds a medicine that has stock sitting on one batch (expiry far away).</summary>
    public static int AddProduct(
        TestDatabase test,
        long costPaisa = 20000,
        long retailPaisa = 30000,
        double batchQty = 100,
        string name = "Panadol 500mg")
    {
        return test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
INSERT INTO products(name, base_unit, box_strips, strip_tablets, cost_paisa, retail_paisa,
                     vip_paisa, doctor_paisa, reorder_level, active, created_at, updated_at)
VALUES(@name, 'tablet', 2, 10, @cost, @retail, 0, 0, 10, 1, @at, @at);",
                new { name, cost = costPaisa, retail = retailPaisa, at = Clock.Now() });

            var productId = (int)test.Database.NextId(connection);

            test.Database.Execute(connection, @"
INSERT INTO batches(product_id, batch_no, expiry_date, expiry_ym, qty_base, cost_paisa, retail_paisa,
                    is_sample, active, created_at)
VALUES(@productId, 'B-1', @expiryDate, @expiryMonth, @qty, @cost, @retail, 0, 1, @at);",
                new { productId, expiryDate = DefaultExpiryDate, expiryMonth = DefaultExpiryMonth,
                    qty = batchQty, cost = costPaisa, retail = retailPaisa, at = Clock.Now() });

            return productId;
        });
    }

    /// <summary>
    /// Adds a customer. A limit of 0 is a hard zero ceiling on new net credit. Credit-sale fixtures
    /// that intend to borrow use <see cref="AddCreditCustomer"/> or set a positive limit explicitly.
    /// The phone is a parameter because the khata screen searches by it, and F-11 tests a shared one.
    /// </summary>
    public static int AddCustomer(
        TestDatabase test,
        string name = "Ali Raza",
        long limitPaisa = 0,
        string? phone = "0300-1234567",
        string category = "normal")
    {
        return test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
INSERT INTO customers(name, phone, category, credit_limit_paisa, balance_paisa, loyalty_points, active, created_at)
VALUES(@name, @phone, @category, @limit, 0, 0, 1, @at);",
                new { name, phone, category, limit = limitPaisa, at = Clock.Now() });

            return (int)test.Database.NextId(connection);
        });
    }

    /// <summary>A credit-sale customer whose test limit is intentionally positive and generous.</summary>
    public static int AddCreditCustomer(
        TestDatabase test,
        string name = "Ali Raza",
        long limitPaisa = 1_000_000_000,
        string? phone = "0300-1234567",
        string category = "normal") =>
        AddCustomer(test, name, limitPaisa, phone, category);

    /// <summary>A supplier with an optional opening payable - the same row the purchase screen creates.</summary>
    public static int AddSupplier(TestDatabase test, string name = "GSK Depot", long openingPaisa = 0,
        long? creditLimitPaisa = null)
    {
        return test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
INSERT INTO suppliers(name, agency, phone, opening_balance_paisa, balance_paisa, active, created_at, credit_limit_paisa)
VALUES(@name, 'GSK', '042-1112233', @opening, @opening, 1, '2026-01-01 09:00:00', @limit);",
                new { name, opening = openingPaisa, limit = creditLimitPaisa ?? PartnerService.DefaultNewSupplierCreditLimitPaisa });

            return (int)test.Database.NextId(connection);
        });
    }

    /// <summary>
    /// Adds a real person (the row, not just an object) and returns the signed-in user. The row is
    /// needed because `sales.user_id` is a foreign key: a made-up id would fail the insert.
    /// </summary>
    public static User AddUser(TestDatabase test, string role)
    {
        var id = test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
INSERT INTO users(name, role, active, created_at) VALUES(@name, @role, 1, @at);",
                new { name = char.ToUpperInvariant(role[0]) + role[1..], role, at = Clock.Now() });

            return (int)test.Database.NextId(connection);
        });

        return new User { Id = id, Name = char.ToUpperInvariant(role[0]) + role[1..], Role = role };
    }

    /// <summary>Test-only direct seeding/corruption, not a production settings authorization door.</summary>
    public static void SeedRawSetting(TestDatabase test, string key, object? value)
    {
        test.Database.Tx(c =>
        {
            var changed = test.Database.Execute(c, "UPDATE settings SET value=@value WHERE key=@key;",
                new { key, value = System.Text.Json.JsonSerializer.Serialize(value) });
            if (changed != 1) throw new InvalidOperationException("A synthetic setting fixture key was not found.");
        });
        test.Settings.Reload();
    }

    /// <summary>A cashier: makes bills, cannot take money out of the shop.</summary>
    public static User Cashier(TestDatabase test) => AddUser(test, "cashier");

    public static PurchaseService Purchases(TestDatabase test) =>
        new(test.Database, test.Audit, new NumberingService(test.Settings), test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    /// <summary>
    /// Represents a legacy direct Cash/Online underpayment as an explicit Split plan without
    /// changing the amount paid, wallet, supplier payable, or bill total. The Credit part is
    /// written explicitly; a zero-paid fixture therefore becomes a Credit-only Split plan.
    /// Full payments and every other route are left for their own tests to exercise directly.
    /// </summary>
    public static PurchaseInput ExplicitSplit(PurchaseInput input, long totalPaisa)
    {
        var route = input.PaidMethod?.Trim().ToLowerInvariant();
        if (route is not ("cash" or "online"))
            throw new ArgumentException("ExplicitSplit is only for a direct cash/online fixture.", nameof(input));
        if (input.PaidPaisa < 0 || input.PaidPaisa >= totalPaisa)
            throw new ArgumentException("ExplicitSplit requires a positive bill and a direct underpayment.", nameof(input));
        if (input.PaymentParts.Count != 0)
            throw new ArgumentException("The fixture already has payment parts.", nameof(input));
        if (route == PaymentRoutes.Cash && !string.IsNullOrWhiteSpace(input.WalletTag))
            throw new ArgumentException("A cash fixture with a wallet must be corrected explicitly.", nameof(input));
        if (route == PaymentRoutes.Online && input.PaidPaisa == 0 && !string.IsNullOrWhiteSpace(input.WalletTag))
            throw new ArgumentException("A zero-paid online fixture cannot retain a wallet in a Credit-only Split plan.", nameof(input));

        var parts = new List<PaymentPart>();
        if (input.PaidPaisa > 0)
        {
            parts.Add(new PaymentPart
            {
                Route = route,
                AmountPaisa = input.PaidPaisa,
                WalletId = route == PaymentRoutes.Online ? input.WalletTag : null
            });
        }
        parts.Add(new PaymentPart
        {
            Route = PaymentRoutes.Credit,
            AmountPaisa = checked(totalPaisa - input.PaidPaisa)
        });
        input.PaidMethod = PaymentRoutes.Split;
        input.WalletTag = null;
        input.PaymentParts = parts;
        return input;
    }

    /// <summary>
    /// The alert board. One factory, so a service constructor that gains a dependency is fixed here
    /// and not in three test files (CS7036 at v0.4.3 came from exactly that copy-paste).
    /// </summary>
    public static AlertLocalStateStore AlertLocalState(TestDatabase test) =>
        new(Path.Combine(Path.GetDirectoryName(test.Database.FilePath)!, "alert-local-state.db"));

    public static AlertService Alerts(TestDatabase test) =>
        new(test.Database, test.Settings, test.Audit,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log,
            localState: AlertLocalState(test));

    /// <summary>Expenses and owner drawings (F-32). One factory: a constructor change is fixed here once.</summary>
    public static ExpenseService CashOut(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    /// <summary>The khata book (F-27). One factory: Collect is used by several test files.</summary>
    public static CustomerLedgerService Ledger(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    /// <summary>Reports (F-34). One factory, so a constructor change breaks in one place.</summary>
    public static ReportService Reports(TestDatabase test) =>
        new(test.Database, test.Settings, new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    /// <summary>The reading side of the black box (F-35). One factory, one constructor change.</summary>
    public static AuditHistoryService AuditHistory(TestDatabase test) =>
        new(test.Database, new PermissionService(test.Database, test.Log, test.Audit), test.Log, test.Settings);

    /// <summary>Customers and suppliers (D-50 added the "new customer" form, so the service is used).</summary>
    public static PartnerService Partners(TestDatabase test) =>
        new(test.Database, test.Audit, test.Log);

    /// <summary>Permissions, for the tests that grant one person an extra module.</summary>
    public static PermissionService Permissions(TestDatabase test) =>
        new(test.Database, test.Log, test.Audit);

    /// <summary>Old udhaar ageing and the recovery slip (F-33). One factory, one constructor change.</summary>
    public static RecoveryService Recovery(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    /// <summary>The drawer (galla), one constructor in one place (v0.35.0, D-92).</summary>
    public static ShiftService Shifts(TestDatabase test) =>
        new(test.Database, test.Audit, new PermissionService(test.Database, test.Log, test.Audit), test.Log,
            new AuthService(test.Database, test.Audit, test.Settings, test.Log));

    /// <summary>
    /// A shop that is allowed to make a bill. Since v0.35.0 a bill needs an **open drawer** - the
    /// owner's rule - so the factories below open one when the test has not. The default zero float
    /// keeps older cash-total assertions unchanged; purchase fixtures can supply the opening float
    /// needed by the new non-negative cash guard without changing production arithmetic.
    /// </summary>
    public static void EnsureDrawerOpen(TestDatabase test, long openingPaisa = 0)
    {
        var shifts = Shifts(test);

        var page = shifts.Page(Owner);
        if (!page.Ok || page.Value is null) throw new InvalidOperationException(page.Error);
        if (page.Value.Current is null)
        {
            var opened = shifts.Open(Owner, openingPaisa, "synthetic cash fixture");
            if (!opened.Ok) throw new InvalidOperationException(opened.Error);
        }
    }

    public static SaleService Sales(TestDatabase test)
    {
        EnsureDrawerOpen(test);

        var permissions = new PermissionService(test.Database, test.Log, test.Audit);
        return new SaleService(test.Database, test.Audit, new NumberingService(test.Settings),
            test.Settings, permissions, test.Log);
    }

    public static HoldCartService Holds(TestDatabase test, SaleService? sales = null)
    {
        var permissions = new PermissionService(test.Database, test.Log, test.Audit);
        return new HoldCartService(test.Database, test.Audit, new NumberingService(test.Settings),
            permissions, sales ?? Sales(test), test.Log);
    }

    /// <summary>Safe local sale/purchase drafts (master Portion 5). One factory, one constructor change.</summary>
    public static DraftService Drafts(TestDatabase test) =>
        new(test.Database, test.Audit, Sales(test), Purchases(test),
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    public static ReturnService Returns(TestDatabase test) =>
        new(test.Database, test.Audit, new NumberingService(test.Settings), test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    public static QuarantineService Quarantine(TestDatabase test) =>
        new(test.Database, test.Audit, new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    public static ReturnReceiptService ReturnReceipts(TestDatabase test) =>
        new(test.Database, test.Settings, test.Log, Permissions(test));

    public static ProvisionalReturnService Provisionals(TestDatabase test) =>
        new(test.Database, test.Audit, new NumberingService(test.Settings),
            new PermissionService(test.Database, test.Log, test.Audit), test.Log, test.Settings);

    public static ProvisionalReceiptService ProvisionalReceipts(TestDatabase test) =>
        new(Provisionals(test), test.Settings, test.Log);

    /// <summary>One-medicine no-bill return with a positive rate per selected unit.</summary>
    public static ProvisionalInput RushReturn(
        int productId,
        double qty = 1,
        string unit = "box",
        long ratePaisa = 60000,
        string? name = "Ali Raza",
        string? phone = "0300-1234567") => new()
    {
        CustomerName = name,
        Phone = phone,
        Reason = "changed mind",
        Lines = new List<ProvisionalLineInput>
        {
            new()
            {
                ProductId = productId,
                QtyEntered = qty,
                RatePaisa = ratePaisa,
                Unit = unit
            }
        }
    };

    /// <summary>The only line of a one-line bill, ready to be returned in full.</summary>
    public static ReturnInput Return(SaleResult sale, double qtyBase, bool restock = true, string reason = "changed mind")
    {
        var itemId = SaleItemIdOf(sale);

        return new ReturnInput
        {
            SaleId = sale.SaleId,
            Reason = reason,
            Restock = restock,
            Lines = new List<ReturnLineInput> { new() { SaleItemId = itemId, QtyBase = qtyBase } }
        };
    }

    /// <summary>Reads the single sale-item id of a one-line bill (the tests never guess ids).</summary>
    public static int SaleItemIdOf(SaleResult sale) => sale.SaleItemIds.Count > 0
        ? sale.SaleItemIds[0]
        : throw new InvalidOperationException("The sale has no lines.");

    /// <summary>One row of the `payments` table, for the split-payment assertions.</summary>
    public sealed class PaymentDbRow
    {
        public string Method { get; set; } = string.Empty;

        public long AmountPaisa { get; set; }
    }

    /// <summary>One line, one unit, no discount - the plainest possible bill.</summary>
    public static SaleInput Cart(
        int productId, int qty = 1, string method = "cash", int? customerId = null, int redeemPoints = 0,
        int? doctorId = null) => new()
    {
        CustomerId = customerId,
        DoctorId = doctorId,
        PaymentMethod = method,
        RedeemPoints = redeemPoints,
        Lines = new List<SaleLineInput>
        {
            new() { ProductId = productId, Unit = "base", Quantity = qty }
        }
    };
}
