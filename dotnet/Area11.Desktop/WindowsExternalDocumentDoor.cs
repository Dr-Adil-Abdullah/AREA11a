using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop;

/// <summary>Explicit Windows alternatives. Shares the approved external projection, NEVER internal report/history.
/// Portion 9 (ج, owner decision 2026-12-02): both routes are page-preview-first - the owner
/// reviews the pages and chooses «Windows / A4…» herself; nothing reaches a driver unseen.</summary>
internal static class WindowsExternalDocumentDoor
{
    public static ServiceResult Sales(AppServices services, User user)
    {
        ServiceResult<ReceiptDocument> Rebuild()
        {
            var period = ExternalDocumentDoor.ChoosePeriod();
            if (period is null) return ServiceResult<ReceiptDocument>.Fail("Cancelled. Nothing was printed.");
            var data = services.ExternalDocuments.Sales(user, period);
            return !data.Ok || data.Value is null
                ? ServiceResult<ReceiptDocument>.Fail(data.Error ?? "The current external sales report could not be prepared.")
                : ServiceResult<ReceiptDocument>.Success(services.ExternalDocuments.SalesPaper(data.Value));
        }

        var built = Rebuild();
        if (!built.Ok || built.Value is null) return ServiceResult.Fail(built.Error ?? "Cancelled. Nothing was printed.");
        PrintPreviewDoor.Show(services, built.Value, Rebuild);
        return ServiceResult.Success();
    }

    public static ServiceResult Product(AppServices services, User user, int productId)
    {
        ServiceResult<ReceiptDocument> Rebuild()
        {
            var period = ExternalDocumentDoor.ChoosePeriod();
            if (period is null) return ServiceResult<ReceiptDocument>.Fail("Cancelled. Nothing was printed.");
            var data = services.ExternalDocuments.Product(user, productId, period);
            return !data.Ok || data.Value is null
                ? ServiceResult<ReceiptDocument>.Fail(data.Error ?? "The current external product history could not be prepared.")
                : ServiceResult<ReceiptDocument>.Success(services.ExternalDocuments.ProductPaper(data.Value));
        }

        var built = Rebuild();
        if (!built.Ok || built.Value is null) return ServiceResult.Fail(built.Error ?? "Cancelled. Nothing was printed.");
        PrintPreviewDoor.Show(services, built.Value, Rebuild);
        return ServiceResult.Success();
    }
}
