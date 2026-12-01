using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop;

/// <summary>Explicit Windows alternatives. Shares the approved external projection, NEVER internal report/history.</summary>
internal static class WindowsExternalDocumentDoor
{
    public static ServiceResult Sales(AppServices services, User user) =>
        WindowsDocumentPrinter.PrintSingle(services, () =>
        {
            var period = ExternalDocumentDoor.ChoosePeriod();
            if (period is null) return ServiceResult<ReceiptDocument>.Fail("Cancelled. Nothing was printed.");
            var data = services.ExternalDocuments.Sales(user, period);
            return !data.Ok || data.Value is null
                ? ServiceResult<ReceiptDocument>.Fail(data.Error ?? "The current external sales report could not be prepared.")
                : ServiceResult<ReceiptDocument>.Success(services.ExternalDocuments.SalesPaper(data.Value));
        });

    public static ServiceResult Product(AppServices services, User user, int productId) =>
        WindowsDocumentPrinter.PrintSingle(services, () =>
        {
            var period = ExternalDocumentDoor.ChoosePeriod();
            if (period is null) return ServiceResult<ReceiptDocument>.Fail("Cancelled. Nothing was printed.");
            var data = services.ExternalDocuments.Product(user, productId, period);
            return !data.Ok || data.Value is null
                ? ServiceResult<ReceiptDocument>.Fail(data.Error ?? "The current external product history could not be prepared.")
                : ServiceResult<ReceiptDocument>.Success(services.ExternalDocuments.ProductPaper(data.Value));
        });
}
