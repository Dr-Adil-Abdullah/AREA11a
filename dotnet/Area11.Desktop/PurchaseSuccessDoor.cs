using System.Windows;
using Area11.Core.Models;
using Area11.Desktop.ViewModels;
using Area11.Desktop.Views;

namespace Area11.Desktop;

/// <summary>Post-commit purchase confirmation only; a display failure never changes the saved result.</summary>
internal static class PurchaseSuccessDoor
{
    /// <summary>
    /// A replay and an unfinished draft marker are not new, clean purchase completions. The
    /// underlying document may be safe, but showing the success window would hide that distinction.
    /// </summary>
    public static bool ShouldShow(PurchaseResult purchase) =>
        !purchase.Warnings.Any(warning =>
            warning.Contains("Already posted", StringComparison.OrdinalIgnoreCase)
            || warning.Contains("draft finalization failed", StringComparison.OrdinalIgnoreCase));

    public static bool Show(AppServices services, PurchaseResult purchase, string printStatus)
    {
        try
        {
            var window = new PurchaseSuccessWindow(new PurchaseSuccessViewModel(services, purchase, printStatus));
            var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(candidate => candidate.IsActive)
                        ?? Application.Current?.MainWindow;
            if (owner is not null) window.Owner = owner;
            window.MaxHeight = Math.Max(1, SystemParameters.WorkArea.Height - 24);
            window.MaxWidth = Math.Max(1, SystemParameters.WorkArea.Width - 24);
            window.ShowDialog();
            return true;
        }
        catch (Exception exception)
        {
            services.Log.Error("The purchase was saved but its confirmation could not open.", exception);
            return false;
        }
    }
}
