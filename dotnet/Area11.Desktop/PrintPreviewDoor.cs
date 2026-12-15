using System.Windows;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Area11.Desktop.ViewModels;
using Area11.Desktop.Views;

namespace Area11.Desktop;

/// <summary>The one UI door to the print preview; view-models do not construct Windows.</summary>
internal static class PrintPreviewDoor
{
    public static void Show(AppServices services, ReceiptDocument document, Func<ServiceResult<ReceiptDocument>>? rebuildDocument = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ShowWindow(services, new PrintPreviewViewModel(services, document, rebuildDocument: rebuildDocument));
    }

    public static void ShowBulk(AppServices services, BulkPrintJob job, Func<ServiceResult<BulkPrintJob>>? rebuildExternal = null)
    {
        ArgumentNullException.ThrowIfNull(job);
        ShowWindow(services, new PrintPreviewViewModel(services, job, rebuildExternal));
    }

    public static bool UsesA4(AppServices services) => string.Equals(
        services.Settings.GetString("printer.bulkFormat").Trim(), MasterFoundationSettings.A4List,
        StringComparison.OrdinalIgnoreCase);

    public static ServiceResult PrintBulk(AppServices services, BulkPrintJob job,
        Func<ServiceResult<BulkPrintJob>> rebuild)
    {
        if (!UsesA4(services)) return services.Printer.PrintBulk(job);
        return PrintBulkWindows(services, rebuild);
    }

    public static ServiceResult PrintBulkWindows(AppServices services, Func<ServiceResult<BulkPrintJob>> rebuild)
    {
        return WindowsDocumentPrinter.Print(services, () =>
        {
            var fresh = rebuild();
            if (!fresh.Ok || fresh.Value is null)
                return ServiceResult<IReadOnlyList<ReceiptDocument>>.Fail(fresh.Error ?? "The documents could not be rebuilt.");
            return DocumentPrintService.Select(fresh.Value, summary: true);
        });
    }

    private static void ShowWindow(AppServices services, PrintPreviewViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(services);
        viewModel.PagesRequested = documents => PagePreviewDoor.Show(services, documents, viewModel.WindowTitle);
        var window = new PrintPreviewWindow(viewModel);
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(candidate => candidate.IsActive)
                    ?? Application.Current?.MainWindow;

        if (owner is not null && !ReferenceEquals(owner, window))
        {
            window.Owner = owner;
        }

        window.ShowDialog();
    }
}
