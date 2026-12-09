using System.Windows;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>
/// The medicine's whole story (owner, 2026-11-30). Read-only: it shows what the list's box cannot,
/// and the editor stays the only place that changes a price, a pack or a shelf location.
///
/// The window owns nothing of the rules - the view-model reads through Core services with the
/// signed-in person's own permissions, and a masked cost comes back as the word "hidden".
/// </summary>
public partial class ProductDetailWindow : Window
{
    public ProductDetailWindow(ProductDetailViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        InitializeComponent();
        DataContext = viewModel;
        Title = viewModel.WindowTitle;
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
