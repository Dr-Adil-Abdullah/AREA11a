using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Area11.Core.Models;
using Area11.Desktop;

// Synthetic renderer only: NO App/AppServices startup, shop database, PrintDialog, PrintQueue or spool call.
internal static class Program
{
    private static int _checks;
    private static void Check(bool value, string name)
    {
        if (!value) throw new InvalidOperationException(name);
        _checks++;
        Console.WriteLine("PASS " + name);
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length > 0 && string.Equals(args[0], "--test-data-settings", StringComparison.Ordinal))
            {
                if (args.Length != 2)
                    throw new InvalidOperationException("Use --test-data-settings with one launcher-created folder.");
                return TestDataIsolationSmoke.Run(args[1]);
            }
            if (args.Length == 1 && string.Equals(args[0], "--physical-audit", StringComparison.Ordinal))
                return PhysicalAuditSmoke.Run();

            var source = new ReceiptDocument
            {
                Copies = 2,
                Lines = new()
                {
                    new("اردو نام", ReceiptAlign.Right, bold: true, doubleHeight: true),
                    new("Selected-period detail", ReceiptAlign.Left)
                }
            };
            var paper = WindowsDocumentPrinter.Build(new[] { source }, 740, 1040);
            Check(paper.PageWidth == 740 && paper.PageHeight == 1040 && paper.PagePadding == new Thickness(24), "driver printable area and margins");
            Check(paper.Background == Brushes.White && paper.Foreground == Brushes.Black, "white paper independent of app theme");
            var sections = paper.Blocks.Cast<Section>().ToArray();
            Check(sections.Length == 2 && !sections[0].BreakPageBefore && sections[1].BreakPageBefore, "logical copies on separate pages");
            var paragraph = (Paragraph)sections[0].Blocks.FirstBlock!;
            Check(((Run)paragraph.Inlines.FirstInline!).Text == "اردو نام", "Unicode retained without ASCII PDF conversion");
            Check(paragraph.FlowDirection == FlowDirection.RightToLeft && paragraph.TextAlignment == TextAlignment.Right, "RTL paragraph and requested alignment");
            Check(paragraph.FontWeight == FontWeights.Bold && paragraph.FontSize == 16, "bold and double-height line");
            Check(((Paragraph)sections[0].Blocks.LastBlock!).FlowDirection == FlowDirection.LeftToRight, "English paragraph direction");

            var longPaper = new ReceiptDocument { Lines = Enumerable.Range(0, 250).Select(i => new ReceiptLine("Line " + i)).ToList() };
            var paginated = WindowsDocumentPrinter.Build(new[] { longPaper }, 740, 1040);
            var paginator = ((IDocumentPaginatorSource)paginated).DocumentPaginator;
            paginator.ComputePageCount();
            Check(paginator.IsPageCountValid && paginator.PageCount > 1, "actual WPF pagination of long content");
            var narrow = WindowsDocumentPrinter.Build(new[] { new ReceiptDocument { Lines = new() { new(new string('W', 500)) } } }, 240, 400);
            var narrowPaginator = ((IDocumentPaginatorSource)narrow).DocumentPaginator;
            narrowPaginator.ComputePageCount();
            Check(narrowPaginator.IsPageCountValid && narrowPaginator.PageCount >= 1, "actual WPF layout of narrow long line");
            var refused = false;
            try { WindowsDocumentPrinter.Build(new[] { source }, double.NaN, 1000); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "invalid driver size refused");
            Check(source.Copies == 2 && source.Lines.Count == 2 && source.Lines[0].Text == "اردو نام", "source receipt unchanged");

            // Portion 9: طویل اردو + مخلوط متن + تالمی/مجموعے — the exact page maker the preview hosts.
            var statement = new ReceiptDocument
            {
                Copies = 1,
                Lines = Enumerable.Range(1, 120).Select(i => new ReceiptLine($"میٹرکس قطار {i} — Paracetamol 500mg", ReceiptAlign.Right))
                    .Concat(new[]
                    {
                        new ReceiptLine("Metry: Total items", ReceiptAlign.Left),
                        new ReceiptLine("کل: Rs 1,234.50 — TOTAL", ReceiptAlign.Right, bold: true, doubleHeight: true)
                    }).ToList()
            };
            var statementPaper = WindowsDocumentPrinter.Build(new[] { statement }, 740, 1040);
            var statementPaginator = ((IDocumentPaginatorSource)statementPaper).DocumentPaginator;
            statementPaginator.ComputePageCount();
            Check(statementPaginator.IsPageCountValid && statementPaginator.PageCount >= 2, "long Urdu statement paginates with totals");
            Check(statementPaper.Background == Brushes.White && statementPaper.Foreground == Brushes.Black, "long statement keeps white paper");
            var allParagraphs = statementPaper.Blocks.Cast<Section>().SelectMany(section => section.Blocks.OfType<Paragraph>()).ToList();
            Check(allParagraphs.Any(paragraph => ((Run)paragraph.Inlines.FirstInline!).Text.Contains("کل: Rs 1,234.50", StringComparison.Ordinal) && paragraph.FontWeight == FontWeights.Bold), "bold total line renders intact");
            Check(allParagraphs.Any(paragraph => ((Run)paragraph.Inlines.FirstInline!).Text.Contains("Metry: Total items", StringComparison.Ordinal) && paragraph.FlowDirection == FlowDirection.LeftToRight), "mixed-language line keeps ITS direction");
            Check(allParagraphs.Count(paragraph => ((Run)paragraph.Inlines.FirstInline!).Text.Contains("میٹرکس قطار", StringComparison.Ordinal)) == 120, "no table row lost on wrap");
            DashboardLayoutSmoke.Run();
            AuditLayoutSmoke.Run();
            PosGridSmoke.Run();
            AccountWalletSmoke.Run();
            ArrowFieldNavigationSmoke.Run();
            ProductLocationLineSmoke.Run();
            _checks += ProductsLayoutSmoke.Run();
            Console.WriteLine($"WPF PAGE SMOKE: {_checks} PASS, 0 FAIL; no printer/dialog/database used.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("WPF PAGE SMOKE FAILED: " + error);
            return 1;
        }
    }
}
