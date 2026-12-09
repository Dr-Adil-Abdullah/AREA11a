using System.Linq;
using System.Windows;
using Area11.Core.Models;

namespace Area11.Desktop;

/// <summary>The one door to the page-by-page preview; view-models never construct windows.</summary>
internal static class PagePreviewDoor
{
    /// <summary>Reference printable area used ONLY for on-screen ISOA4 preview; the real print
    /// call uses the driver's own printable area (ISOA4 tickets ± a few mm).</summary>
    public const double ReferenceWidth = 740;
    public const double ReferenceHeight = 1040;

    public static void Show(AppServices services, IReadOnlyList<ReceiptDocument> documents, string title)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(documents);
        if (documents.Count == 0) throw new InvalidOperationException("There is nothing to preview.");

        var paper = WindowsDocumentPrinter.Build(documents, ReferenceWidth, ReferenceHeight);
        var window = new Views.PagePreviewWindow(paper, title);
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(candidate => candidate.IsActive)
                    ?? Application.Current?.MainWindow;
        if (owner is not null && !ReferenceEquals(owner, window)) window.Owner = owner;
        window.ShowDialog();
    }
}
