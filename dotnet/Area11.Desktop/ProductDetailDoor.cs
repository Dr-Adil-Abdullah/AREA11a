using System.Windows;
using Area11.Core.Models;
using Area11.Desktop.ViewModels;
using Area11.Desktop.Views;

namespace Area11.Desktop;

/// <summary>
/// The one UI door to a medicine's detail window. View-models never construct Windows (the same rule
/// the history door follows), and the detail window is opened from one place - the stock list's
/// boxes - so there is one behaviour to explain and one place to change it.
/// </summary>
internal static class ProductDetailDoor
{
    public static void Show(AppServices services, User user, int productId,
        ProductReadPurpose purpose = ProductReadPurpose.Catalog)
    {
        if (productId <= 0)
        {
            return;
        }

        var viewModel = new ProductDetailViewModel(services, user, productId, purpose);
        var window = new ProductDetailWindow(viewModel);
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(candidate => candidate.IsActive)
                    ?? Application.Current?.MainWindow;

        if (owner is not null && !ReferenceEquals(owner, window))
        {
            window.Owner = owner;
        }

        window.ShowDialog();
    }
}
