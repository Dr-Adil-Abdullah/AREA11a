using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop;

/// <summary>Windows driver printing, including Microsoft Print to PDF. Never sends RAW bytes.</summary>
internal static class WindowsDocumentPrinter
{
    public static ServiceResult Print(AppServices services,
        Func<ServiceResult<IReadOnlyList<ReceiptDocument>>> rebuild)
    {
        var origin = services.CurrentUser;
        PrintDialog? dialog = null;
        return DocumentPrintService.Print(() =>
        {
            dialog = new PrintDialog
            {
                UserPageRangeEnabled = false, // All pages; no silently ignored page-range selection.
                SelectedPagesEnabled = false,
                CurrentPageEnabled = false
            };
            dialog.PrintTicket.PageMediaSize = new PageMediaSize(PageMediaSizeName.ISOA4);
            return dialog.ShowDialog();
        }, () => origin is not null && ReferenceEquals(services.CurrentUser, origin) && services.CheckInteractiveSession(),
        rebuild, documents =>
        {
            if (dialog is null) throw new InvalidOperationException("No accepted Windows printer selection.");
            var paper = Build(documents, dialog.PrintableAreaWidth, dialog.PrintableAreaHeight);
            dialog.PrintDocument(((IDocumentPaginatorSource)paper).DocumentPaginator, documents[0].Title);
        });
    }

    // The printable area comes from the accepted driver ticket, not the receipt's thermal character width.
    private static FlowDocument Build(IReadOnlyList<ReceiptDocument> documents, double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width < 96 || height < 96)
            throw new InvalidOperationException("The selected printer returned an invalid printable area.");
        var paper = new FlowDocument
        {
            PageWidth = width,
            PageHeight = height,
            PagePadding = new Thickness(24),
            ColumnWidth = width,
            FontFamily = new FontFamily("Consolas, Nirmala UI, Segoe UI"),
            FontSize = 11,
            Background = Brushes.White,
            Foreground = Brushes.Black
        };
        var first = true;
        foreach (var document in documents)
        {
            for (var copy = 0; copy < Math.Max(1, document.Copies); copy++)
            {
                var section = new Section { BreakPageBefore = !first };
                first = false;
                foreach (var line in document.Lines)
                {
                    var paragraph = new Paragraph(new Run(line.Text))
                    {
                        Margin = new Thickness(0, 0, 0, 2),
                        FontWeight = line.Bold ? FontWeights.Bold : FontWeights.Normal,
                        FontSize = line.DoubleHeight ? 16 : 11,
                        TextAlignment = line.Align switch
                        {
                            ReceiptAlign.Center => TextAlignment.Center,
                            ReceiptAlign.Right => TextAlignment.Right,
                            _ => TextAlignment.Left
                        },
                        FlowDirection = line.Text.Any(character => character is >= '\u0590' and <= '\u08FF')
                            ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
                    };
                    section.Blocks.Add(paragraph);
                }
                paper.Blocks.Add(section);
            }
        }
        return paper;
    }
}
