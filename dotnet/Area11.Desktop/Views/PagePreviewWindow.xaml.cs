using System;
using System.Windows;
using System.Windows.Documents;

namespace Area11.Desktop.Views;

/// <summary>
/// Portion 9 (page-by-page preview): the exact same <see cref="FlowDocument"/> that the Windows
/// printer path builds is shown page by page on screen. Nothing is re-authored, re-typed or
/// re-measured to a different pipeline - the preview IS the printable document. WPF pagination
/// is the same pagination the driver sees. Code-behind only hosts the document and closes.
/// </summary>
public partial class PagePreviewWindow : Window
{
    public PagePreviewWindow(FlowDocument paper, string windowTitle)
    {
        ArgumentNullException.ThrowIfNull(paper);

        InitializeComponent();
        PagesReader.Document = paper;
        Title = windowTitle;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
