using System.Windows;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

internal static class PurchaseCashConfirmation
{
    public static ServiceResult Review(AppServices services, User user, PurchaseInput input)
    {
        var result = services.Purchases.CheckCashBeforePosting(user, input, services.Shifts);
        if (!result.Ok || result.Warnings.Count == 0) return result;
        return MessageBox.Show(string.Join("\n", result.Warnings), "Check purchase cash",
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes
            ? ServiceResult.Success() : ServiceResult.Fail("Cancelled. No purchase was posted.");
    }
}
