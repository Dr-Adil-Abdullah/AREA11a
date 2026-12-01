using System.Windows;
using Area11.Core.Models;
using Area11.Core.Utils;
using Area11.Desktop.Views;

namespace Area11.Desktop;

/// <summary>Mandatory per-action external period/warning. No all-time route or remembered consent.
/// Exact single-invoice/collection/handover/order routes deliberately do not enter this door.</summary>
internal static class ExternalDocumentDoor
{
    public static ExternalDocumentPeriod? ChoosePeriod(string? seedMonth = null)
    {
        var window = new ExternalPeriodWindow(seedMonth);
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(candidate => candidate.IsActive)
                    ?? Application.Current?.MainWindow;
        if (owner is not null) window.Owner = owner;
        return window.ShowDialog() == true ? window.Period : null;
    }

    public static (bool Ok, string Message) PrintAccounts(AppServices services, User user, IReadOnlyList<int> ids, bool supplier, bool preview = false, string? seedMonth = null)
    {
        var pinnedIds = ids.Distinct().ToArray(); // A modal prompt must not change the selected identities.
        if (!preview && pinnedIds.Length > 1 && PrintPreviewDoor.UsesA4(services))
        {
            // Ask for Windows printer first; period/warning and current read happen ONCE afterwards.
            var pageResult = PrintPreviewDoor.PrintBulkWindows(services,
                () => PrepareAccounts(services, user, pinnedIds, supplier, seedMonth));
            return (pageResult.Ok, pageResult.Ok ? "Statements submitted to the selected Windows queue."
                : pageResult.Error ?? "Windows printing did not finish.");
        }
        var job = PrepareAccounts(services, user, pinnedIds, supplier, seedMonth);
        if (!job.Ok || job.Value is null) return (false, job.Error ?? "Nothing was prepared.");
        if (preview)
        {
            PrintPreviewDoor.ShowBulk(services, job.Value, () => PrepareAccounts(services, user, pinnedIds, supplier));
            return (true, "External statement preview closed.");
        }
        var result = pinnedIds.Length == 1 ? services.Printer.Print(job.Value.Documents[0]) : PrintPreviewDoor.PrintBulk(services, job.Value, () => PrepareAccounts(services, user, pinnedIds, supplier));
        return (result.Ok, result.Ok ? "Selected-period statements sent to the printer." : result.Error ?? "The printer did not answer.");
    }

    private static ServiceResult<BulkPrintJob> PrepareAccounts(AppServices services, User user, IReadOnlyList<int> ids, bool supplier, string? seedMonth = null)
    {
        if (ids.Count == 0 || ids.Any(id => id <= 0)) return ServiceResult<BulkPrintJob>.Fail("Pick an account first.");
        var period = ChoosePeriod(seedMonth);
        if (period is null) return ServiceResult<BulkPrintJob>.Fail("Cancelled. Nothing was printed or shared.");
        var accounts = new List<ExternalAccountStatement>();
        foreach (var id in ids)
        {
            var data = supplier ? services.ExternalDocuments.Supplier(user, id, period) : services.ExternalDocuments.Customer(user, id, period);
            if (!data.Ok || data.Value is null)
                return ServiceResult<BulkPrintJob>.Fail(data.Error ?? "An account could not be prepared; nothing was printed.");
            accounts.Add(data.Value);
        }
        return ServiceResult<BulkPrintJob>.Success(services.ExternalDocuments.AccountBatchPaper(accounts));
    }

    /// <summary>Profile/share buttons use the same bounded account, not a hidden lifetime summary.</summary>
    public static (bool Ok, string Message) ShareAccount(AppServices services, User user, int id, bool supplier)
    {
        var period = ChoosePeriod();
        if (period is null) return (false, "Cancelled. Nothing was printed or shared.");
        var data = supplier ? services.ExternalDocuments.Supplier(user, id, period) : services.ExternalDocuments.Customer(user, id, period);
        if (!data.Ok || data.Value is null) return (false, data.Error ?? "The account could not be prepared.");
        var document = services.ExternalDocuments.AccountPaper(data.Value);
        return WhatsAppFlow.Send(services, data.Value.Phone, document.PlainText, document.Title,
            document.Lines.Select(line => line.Text), "statement-" + data.Value.Name + ".pdf");
    }

    public static (bool Ok, string Message) Sales(AppServices services, User user, bool share)
    {
        var period = ChoosePeriod();
        if (period is null) return (false, "Cancelled. Nothing was printed or shared.");
        var data = services.ExternalDocuments.Sales(user, period);
        if (!data.Ok || data.Value is null) return (false, data.Error ?? "The sales summary could not be prepared.");
        var document = services.ExternalDocuments.SalesPaper(data.Value);
        if (share) return WhatsAppFlow.Send(services, null, document.PlainText, document.Title,
            document.Lines.Select(line => line.Text), "sales-summary.pdf");
        var result = services.Printer.Print(document);
        return (result.Ok, result.Ok ? "External sales summary sent to the printer." : result.Error ?? "The printer did not answer.");
    }

    public static (bool Ok, string Message) Product(AppServices services, User user, int id, bool share)
    {
        var period = ChoosePeriod();
        if (period is null) return (false, "Cancelled. Nothing was printed or shared.");
        var data = services.ExternalDocuments.Product(user, id, period);
        if (!data.Ok || data.Value is null) return (false, data.Error ?? "The medicine history could not be prepared.");
        var document = services.ExternalDocuments.ProductPaper(data.Value);
        if (share) return WhatsAppFlow.Send(services, null, document.PlainText, document.Title,
            document.Lines.Select(line => line.Text), "history-" + data.Value.Name + ".pdf");
        var result = services.Printer.Print(document);
        return (result.Ok, result.Ok ? "Selected-period history sent to the printer." : result.Error ?? "The printer did not answer.");
    }
}
