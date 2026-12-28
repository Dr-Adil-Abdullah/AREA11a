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
        Check(view.FindName("BinDetail") is Border, "bin detail is present without an inline naming panel");
        Check(model.LocationCabinets.Count == 1, "cabinet selector is populated");
        var layoutEditor = new PhysicalAuditLocationEditorViewModel(physicalAudit, owner, cabinetId);
        Check(layoutEditor.LocationRows.Count == 2 && layoutEditor.LocationColumns.Count == 2,
            "layout popup loaded both dimensions");
        Check(layoutEditor.LocationPreview.Contains("Preview:", StringComparison.Ordinal),
            "layout popup preview is populated");
        layoutEditor.LocationColumns[0].CustomName = "A";
        layoutEditor.MoveColumnDownCommand.Execute(layoutEditor.LocationColumns[0]);
        layoutEditor.SaveCommand.Execute(null);
        Check(layoutEditor.SavedSuccessfully, "layout popup saved names and display order");
        model.RefreshAfterLocationEditor();
        var cabinetEditor = new PhysicalAuditCabinetEditorViewModel(physicalAudit, owner, cabinetId);
        Check(!cabinetEditor.HasChanges, "cabinet popup starts with a clean draft");
        cabinetEditor.CabinetName = "Smoke cabinet renamed";
        cabinetEditor.SaveCommand.Execute(null);
        Check(cabinetEditor.SavedSuccessfully, "Cabinet Settings popup saved a rename");
        model.RefreshAfterCabinetEditor(cabinetEditor.SavedCabinetId);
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

        // Real owner naming popup: use its view model directly so CI never blocks on ShowDialog.
        model.ShowAllCabinetsCommand.Execute(null);
        var smokeCabinet = model.Cabinets.First();
        model.OpenCabinetCommand.Execute(smokeCabinet);
        var smokeBin = model.Cabinets.SelectMany(cabinet => cabinet.Bins).First();
        model.OpenBinCommand.Execute(smokeBin);
        Check(view.FindName("BinDetail") is Border, "bin detail remains visible beside the popup action");
        var renameEditor = new RenameBinViewModel(physicalAudit, owner, smokeBin);
        renameEditor.CustomName = "Smoke01";
        renameEditor.SaveCommand.Execute(null);
        Check(renameEditor.SavedSuccessfully, "Rename Bin popup saved a custom name");
        model.RefreshAfterRenameBin(smokeBin.Id);
        Render(view);
        Capture(view, Path.Combine(output, "06-location-names.png"));
        var currentSmokeBin = physicalAudit.LoadBoard(owner, asOfDate: Clock.Today()).Value!
            .AllBins.Single(item => item.Id == smokeBin.Id);
        var clearEditor = new RenameBinViewModel(physicalAudit, owner, currentSmokeBin);
        clearEditor.ClearToAutoCommand.Execute(null);
        Check(clearEditor.SavedSuccessfully, "Clear to Auto popup saved");
        model.RefreshAfterRenameBin(smokeBin.Id);
        Check(physicalAudit.LocationHistory(owner, smokeBin.Id).Value!.Any(row => row.Operation == "clear_auto"),
            "Clear to Auto history rendered");
        Render(view);
        Capture(view, Path.Combine(output, "07-clear-auto.png"));

        // Cabinet lifecycle popup coverage, still entirely on the disposable database.
        var addCabinetEditor = new PhysicalAuditCabinetEditorViewModel(physicalAudit, owner);
        addCabinetEditor.CabinetName = "Smoke second cabinet";
        addCabinetEditor.RowsText = "1";
        addCabinetEditor.ColumnsText = "1";
        addCabinetEditor.SaveCommand.Execute(null);
        Check(addCabinetEditor.SavedSuccessfully && addCabinetEditor.SavedCabinetId is > 0,
            "Add Cabinet popup created a synthetic cabinet");
        var secondCabinetId = addCabinetEditor.SavedCabinetId!.Value;
        var removeCabinetEditor = new PhysicalAuditCabinetEditorViewModel(physicalAudit, owner, secondCabinetId);
        removeCabinetEditor.RemoveCommand.Execute(null);
        Check(removeCabinetEditor.SavedSuccessfully, "Cabinet Settings popup soft-removed a cabinet");
        var restoreCabinetEditor = new PhysicalAuditCabinetEditorViewModel(physicalAudit, owner, secondCabinetId);
        restoreCabinetEditor.RestoreCommand.Execute(null);
        Check(restoreCabinetEditor.SavedSuccessfully, "Cabinet Settings popup restored a cabinet");
        model.RefreshAfterCabinetEditor(secondCabinetId);

        // The editor selector and the board have independent selection and search state.
        var selectionModel = new PhysicalAuditViewModel(physicalAudit, owner);
        Check(selectionModel.Cabinets.Count == 2, "initial board keeps every active cabinet visible");
        var firstCabinet = selectionModel.LocationCabinets.First(cabinet => cabinet.Active);
        var otherCabinet = selectionModel.LocationCabinets.First(cabinet =>
            cabinet.Active && cabinet.Id != firstCabinet.Id);
        selectionModel.OpenCabinetCommand.Execute(firstCabinet);
        selectionModel.SelectedLocationCabinet = otherCabinet;
        Check(selectionModel.Cabinets.Count == 1 && selectionModel.Cabinets[0].Id == firstCabinet.Id,
            "editor choice does not change the board selection");
        selectionModel.CabinetSearchText = "second";
        Check(selectionModel.Cabinets.Count == 1 && selectionModel.Cabinets[0].Id == firstCabinet.Id,
            "editor search does not filter the board");
        selectionModel.RefreshCommand.Execute(null);
        Check(selectionModel.Cabinets.Count == 1 && selectionModel.Cabinets[0].Id == firstCabinet.Id
            && selectionModel.SelectedLocationCabinet?.Id == otherCabinet.Id,
            "reload preserves independent board and editor choices");
        selectionModel.ShowAllCabinetsCommand.Execute(null);
        selectionModel.RefreshCommand.Execute(null);
        Check(selectionModel.Cabinets.Count == 2, "Show All survives a layout reload");
        selectionModel.BackCommand.Execute(null);
        Check(selectionModel.Cabinets.Count == 1 && selectionModel.Cabinets[0].Id == firstCabinet.Id
            && selectionModel.SelectedLocationCabinet?.Id == otherCabinet.Id
            && selectionModel.CabinetSearchText == "second",
            "Back restores board selection, editor choice and editor search");

        // Part 3: single click is selection only; double-click creates the large details editor.
        // The second synthetic batch proves multiple batch rows can be drafted and saved together.
        var popupBin = physicalAudit.LoadBoard(owner, asOfDate: Clock.Today()).Value!.AllBins.Single(item => item.Id == smokeBin.Id);
        model.ShowAllCabinetsCommand.Execute(null);
        model.SelectBin(popupBin);
        Check(model.SelectedBin?.Id == popupBin.Id && !model.IsBinVisible, "single click selects without opening inline details");
        database.Tx(connection =>
        {
            var expiry = DateTime.Today.AddDays(20);
            var stamp = Clock.Now();
            database.Execute(connection, @"
INSERT INTO batches(product_id,batch_no,expiry_date,expiry_ym,qty_base,cost_paisa,retail_paisa,is_sample,active,created_at)
VALUES(@productId,'SMOKE-2',@expiry,@expiryYm,40,20000,30000,0,1,@at);",
                new { productId, expiry = expiry.ToString("yyyy-MM-dd"), expiryYm = expiry.ToString("yyyy-MM"), at = stamp });
        });
        // The rendered view normally opens a modal ShowDialog. Detach it for this command-level
        // smoke test so CI exercises the editor without blocking on a user dialog.
        view.DataContext = null;
        model.OpenBinDetailsCommand.Execute(popupBin);
        var stockEditor = model.BinStockEditor;
        Check(stockEditor is not null && stockEditor.DraftRows.Count == 1, "double-click opens bin details with contained batch");
        var stockWindow = new PhysicalAuditBinStockWindow(stockEditor!);
        Check(ReferenceEquals(stockWindow.DataContext, stockEditor), "large bin details popup XAML loaded");
        stockWindow.Close();
        var beforeCancel = database.Read(connection => database.QuerySingle<int>(connection,
            "SELECT COUNT(1) FROM physical_audit_locations;"));
        stockEditor!.CancelCommand.Execute(null);
        Check(!stockEditor.SavedSuccessfully && beforeCancel == database.Read(connection => database.QuerySingle<int>(connection,
            "SELECT COUNT(1) FROM physical_audit_locations;")), "Cancel writes no location row");
        stockEditor.ProductSearchText = "Smoke medicine";
        var productChoice = stockEditor.ProductChoices.Single(row => row.ProductId == productId);
        stockEditor.ChooseProductCommand.Execute(productChoice);
        stockEditor.BatchSearchText = "SMOKE-2";
        Check(stockEditor.BatchChoices.Count == 1 && stockEditor.BatchChoices[0].BatchNo == "SMOKE-2",
            "instant batch search filters the chosen product");
        var secondBatch = stockEditor.BatchChoices.Single();
        secondBatch.IsSelected = true;
        secondBatch.QuantityText = "5";
        stockEditor.AddSelectedBatchesCommand.Execute(null);
        Check(stockEditor.DraftRows.Count == 2 && stockEditor.DraftRows.Count(row => row.BatchNo == "SMOKE-2") == 1,
            "multiple batch draft rows contain individual quantities");
        stockEditor.SaveCommand.Execute(null);
        Check(stockEditor.SavedSuccessfully, "Part 3 Save commits the draft");
        model.RefreshAfterBinStock(stockEditor.Bin);
        var refreshedBin = physicalAudit.LoadBoard(owner, asOfDate: Clock.Today()).Value!.AllBins.Single(item => item.Id == smokeBin.Id);
        Check(refreshedBin.Items.Any(item => item.BatchNo == "SMOKE-2" && item.AssignedQtyBase == 5),
            "Save refreshes the same bin map quantity");
        Check(model.SelectedBin?.Id == refreshedBin.Id, "Save returns to the same cabinet and bin");
        var secondStock = physicalAudit.BatchOptions(owner, productId).Value!.Single(row => row.BatchNo == "SMOKE-2");
        Check(secondStock.TotalStockBase == 40 && secondStock.UnassignedQtyBase == 35,
            "relocation leaves Total Stock unchanged and updates Unassigned");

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
