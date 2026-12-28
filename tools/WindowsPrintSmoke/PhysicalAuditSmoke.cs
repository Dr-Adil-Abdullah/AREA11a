using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Area11.Desktop.ViewModels;
using Area11.Desktop.Views;

/// <summary>
/// Real WPF rendering for Physical Audit against a disposable, fully migrated database.
/// This entry point never opens the shop database, a printer, a dialog or a real user session.
/// </summary>
internal static class PhysicalAuditSmoke
{
    private const int Width = 1280;
    private const int Height = 900;
    private static int _checks;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("Physical Audit smoke: " + name);
        _checks++;
        Console.WriteLine("PASS physical audit: " + name);
    }

    private static void Saved(ServiceResult result, string name) =>
        Check(result.Ok, name + (result.Ok ? string.Empty : ": " + result.Error));

    public static int Run()
    {
        var app = new Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Area11;component/Resources/Theme.xaml")
        });

        var output = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),
            "TestResults", "physical-audit"));
        Directory.CreateDirectory(output);
        var work = Path.Combine(Path.GetTempPath(), "area11-physical-audit-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);

        var database = new Database(Path.Combine(work, "area11.db"), pooling: false, durable: false);
        var log = new LogService(Path.Combine(work, "logs"));
        new MigrationRunner(database, log).ApplyPending();
        var audit = new AuditService(database, log);
        var permissions = new PermissionService(database, log, audit);
        var settings = new SettingsService(database, audit, log, permissions);
        settings.EnsureDefaults();
        settings.Reload();
        new SeedService(database, log).Seed();
        var physicalAudit = new PhysicalAuditService(database, audit, settings, permissions, log);
        var owner = database.Read(connection => database.QuerySingle<User>(connection,
            "SELECT id,name,role,active FROM users WHERE role='owner' AND active=1 ORDER BY id LIMIT 1;"))
            ?? throw new InvalidOperationException("Physical Audit smoke: synthetic owner is missing");
        Check(owner.Id > 0, "synthetic owner exists");

        // A new shop has a useful empty state before any cabinet or product is created.
        var emptyModel = new PhysicalAuditViewModel(physicalAudit, owner);
        Check(emptyModel.EmptyHint is { PageTitle: "Audit" } empty
            && empty.Advice.Contains("cabinet", StringComparison.OrdinalIgnoreCase), "empty Audit advice");
        var emptyView = new PhysicalAuditView { DataContext = emptyModel };
        Render(emptyView);
        Capture(emptyView, Path.Combine(output, "01-empty.png"));

        var productId = SeedProduct(database);
        Saved(physicalAudit.CreateCabinet(owner, "Smoke cabinet", 2, 2), "create cabinet");
        var cabinetId = physicalAudit.Layout(owner).Value!.Single().Id;
        Saved(physicalAudit.EnsureBin(owner, cabinetId, 1, 1), "prepare bin");
        var board = physicalAudit.LoadBoard(owner, asOfDate: Clock.Today()).Value!;
        var bin = Bin(board, cabinetId, 1, 1);
        var batch = physicalAudit.BatchChoices(owner).Value!.Single(row => row.ProductId == productId);
        Saved(physicalAudit.AssignStock(owner, new PhysicalAuditLocationInput
        {
            BinId = bin.Id, BatchId = batch.BatchId, BookQtyBase = 100
        }), "assign batch without stock movement");

        var run = physicalAudit.StartRun(owner, new PhysicalAuditRunInput { RunDate = Clock.Today() });
        Saved(run, "start run");
        board = physicalAudit.LoadBoard(owner, asOfDate: Clock.Today()).Value!;
        bin = Bin(board, cabinetId, 1, 1);
        var location = bin.Items.Single();
        Saved(physicalAudit.SaveBinCounts(owner, bin.Id, new[]
        {
            new PhysicalAuditCountInput { LocationId = location.LocationId, CountedQtyBase = 90 }
        }, runId: run.Value!.Id), "save count and automatic tick");
        Saved(physicalAudit.CompleteRun(owner, run.Value.Id), "complete run");

        var model = new PhysicalAuditViewModel(physicalAudit, owner);
        var view = new PhysicalAuditView { DataContext = model };
        Render(view);
        Check(((StackPanel)view.FindName("CabinetHost")!).Children.Count > 0, "real cabinet grid rendered");
        Check(view.FindName("LocationNameEditor") is Border, "row and column name editor is present");
        Check(view.FindName("LocationCabinetCombo") is ComboBox, "cabinet name picker is present");
        Check(model.LocationPreview.Contains("Preview:", StringComparison.Ordinal), "row and column preview is populated");
        Capture(view, Path.Combine(output, "02-current.png"));

        model.SelectedTab = 1;
        Render(view);
        Check(model.HistoryRows.Count == 1, "history rendered from the completed run");
        Capture(view, Path.Combine(output, "03-history.png"));

        model.SelectedTab = 2;
        Render(view);
        Check(model.ReportRows.Count == 3, "run, cabinet and bin reports rendered");
        Capture(view, Path.Combine(output, "04-reports.png"));

        model.SelectedTab = 0;
        model.SelectedFilter = "Expired";
        Render(view);
        Check(model.EmptyHint?.Searched == true
            && !model.Cabinets.SelectMany(cabinet => cabinet.Bins).Any(), "filtered empty state is explained");
        Capture(view, Path.Combine(output, "05-filtered-empty.png"));

        // Real owner naming screen: open the synthetic cabinet/bin, save a custom name, capture it,
        // then Clear to Auto and verify that the same bin returns to its generated label.
        model.ShowAllCabinetsCommand.Execute(null);
        var smokeCabinet = model.Cabinets.First();
        model.OpenCabinetCommand.Execute(smokeCabinet);
        var smokeBin = model.Cabinets.SelectMany(cabinet => cabinet.Bins).First();
        model.OpenBinCommand.Execute(smokeBin);
        Check(view.FindName("BinNameEditor") is Border, "rename bin panel is present");
        Check(view.FindName("BinCustomNameBox") is TextBox, "custom bin name input is present");
        model.BinCustomName = "Smoke bin";
        model.SaveBinNameCommand.Execute(null);
        Check(model.SelectedBin?.CustomName == "Smoke bin", "custom bin name saved through ViewModel");
        Render(view);
        Capture(view, Path.Combine(output, "06-location-names.png"));
        model.ClearBinNameCommand.Execute(null);
        Check(model.SelectedBin?.CustomName is null, "Clear to Auto restores generated label");
        Check(model.LocationHistoryRows.Any(row => row.Operation == "clear_auto"), "Clear to Auto history rendered");
        Render(view);
        Capture(view, Path.Combine(output, "07-clear-auto.png"));

        Console.WriteLine($"PHYSICAL AUDIT WPF SMOKE: {_checks} PASS, 0 FAIL; screenshots: {output}");
        return 0;
    }

    private static int SeedProduct(Database database) => database.Tx(connection =>
    {
        var expiry = DateTime.Today.AddDays(10);
        var stamp = Clock.Now();
        database.Execute(connection, @"
INSERT INTO products(name, base_unit, box_strips, strip_tablets, cost_paisa, retail_paisa,
                     vip_paisa, doctor_paisa, reorder_level, active, created_at, updated_at)
VALUES('Smoke medicine', 'tablet', 2, 10, 20000, 30000, 0, 0, 10, 1, @at, @at);",
            new { at = stamp });
        var productId = (int)database.NextId(connection);
        database.Execute(connection, @"
INSERT INTO batches(product_id, batch_no, expiry_date, expiry_ym, qty_base, cost_paisa, retail_paisa,
                    is_sample, active, created_at)
VALUES(@productId, 'SMOKE-1', @expiry, @expiryYm, 100, 20000, 30000, 0, 1, @at);",
            new
            {
                productId,
                expiry = expiry.ToString("yyyy-MM-dd"),
                expiryYm = expiry.ToString("yyyy-MM"),
                at = stamp
            });
        return productId;
    });

    private static PhysicalAuditBin Bin(PhysicalAuditBoard board, int cabinetId, int row, int column) =>
        board.Cabinets.Single(cabinet => cabinet.Id == cabinetId).Bins.Single(bin =>
            bin.RowNumber == row && bin.ColumnNumber == column);

    private static void Render(PhysicalAuditView view)
    {
        view.Width = Width;
        view.Height = Height;
        view.Measure(new Size(Width, Height));
        view.Arrange(new Rect(0, 0, Width, Height));
        view.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        view.UpdateLayout();
    }

    private static void Capture(PhysicalAuditView view, string path)
    {
        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(path)) encoder.Save(stream);
        Check(File.Exists(path) && new FileInfo(path).Length > 0, "screenshot " + Path.GetFileName(path));
        var pixels = new byte[Width * Height * 4];
        bitmap.CopyPixels(pixels, Width * 4, 0);
        var contentPixels = 0;
        for (var index = 0; index < pixels.Length; index += 4)
        {
            if (pixels[index + 3] != 0
                && (pixels[index] != 255 || pixels[index + 1] != 255 || pixels[index + 2] != 255))
                contentPixels++;
        }
        Check(contentPixels > 500, "screenshot contains rendered content " + Path.GetFileName(path));
    }
}
