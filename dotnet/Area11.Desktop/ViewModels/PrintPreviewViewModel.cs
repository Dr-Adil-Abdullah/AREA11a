using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// Portion 11: the exact text the printer will receive, on the screen before the paper moves.
/// Paper costs money and a wrong paper width loses the last column, so every bulk print and every
/// reprint from the history pages can pass through here; printing itself stays one button.
/// </summary>
public sealed class PrintPreviewViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly ReceiptDocument? _document;
    private BulkPrintJob? _job;
    private readonly Func<ServiceResult<BulkPrintJob>>? _rebuildExternal;
    private readonly Func<ServiceResult<ReceiptDocument>>? _rebuildDocument;
    private string _previewText = string.Empty;

    private string _statusText = string.Empty;
    private bool _isStatusError;

    public PrintPreviewViewModel(AppServices services, ReceiptDocument document, Func<ServiceResult<BulkPrintJob>>? rebuildExternal = null,
        Func<ServiceResult<ReceiptDocument>>? rebuildDocument = null)
    {
        _services = services;
        _document = document ?? throw new ArgumentNullException(nameof(document));
        _rebuildDocument = rebuildDocument;
        _rebuildExternal = rebuildExternal;

        Title = "Preview - " + _document.Title;
        PreviewText = _document.PlainText;
        PrintCommand = new RelayCommand(Print);
        PrintWindowsCommand = new RelayCommand(PrintWindows);
    }

    public PrintPreviewViewModel(AppServices services, BulkPrintJob job, Func<ServiceResult<BulkPrintJob>>? rebuildExternal = null)
    {
        _services = services;
        _job = job ?? throw new ArgumentNullException(nameof(job));
        _rebuildExternal = rebuildExternal;

        Title = "Preview - " + job.Title + " (" + job.Documents.Count + ")";
        PreviewText = Combine(job);
        PrintCommand = new RelayCommand(Print);
        PrintWindowsCommand = new RelayCommand(PrintWindows);
    }

    public string Title { get; }

    /// <summary>The window title carries the shop's app name (v0.69.0, de-workshop).</summary>
    public string WindowTitle => AppDisplayName + " — " + Title;

    private string AppDisplayName
    {
        get
        {
            var name = _services.Settings.GetString("brand.appName").Trim();
            return name.Length == 0 ? "Area11" : name;
        }
    }

    /// <summary>The paper text, cut to the printer's width - monospaced on the screen.</summary>
    public string PreviewText { get => _previewText; private set => SetProperty(ref _previewText, value); }

    public RelayCommand PrintCommand { get; }

    public RelayCommand PrintWindowsCommand { get; }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool IsStatusError
    {
        get => _isStatusError;
        private set => SetProperty(ref _isStatusError, value);
    }

    private static string Combine(BulkPrintJob job)
    {
        var parts = new List<string>();
        if (job.Summary is not null) parts.Add(job.Summary.PlainText);
        parts.AddRange(job.Documents.Select(document => document.PlainText));
        return string.Join(Environment.NewLine + new string('=', 32) + Environment.NewLine, parts);
    }

    private void Print()
    {
        if ((_job is not null || _rebuildExternal is not null) && PrintPreviewDoor.UsesA4(_services))
        {
            PrintWindows();
            return;
        }
        if (_rebuildExternal is not null)
        {
            var fresh = _rebuildExternal(); // New period confirmation and current authorization for EVERY click.
            if (!fresh.Ok || fresh.Value is null)
            {
                _job = null;
                PreviewText = string.Empty;
                SetStatus(fresh.Error ?? "The external statements could not be rebuilt. Nothing was printed.", true);
                return; // Never fall back to the cached document after cancellation/access failure.
            }
            _job = fresh.Value;
            PreviewText = Combine(_job);
        }
        var printed = _job is null
            ? _services.Printer.Print(_document!)
            : _services.Printer.PrintBulk(_job);

        if (printed.Ok)
        {
            SetStatus(_job is null ? "Sent to the printer." : "Sent " + _job.Documents.Count + " to the printer.", false);
            return;
        }

        SetStatus(printed.Error ?? "The printer did not answer.", true);
    }

    private void PrintWindows()
    {
        var summary = _job is not null && PrintPreviewDoor.UsesA4(_services);
        var printed = WindowsDocumentPrinter.Print(_services, () =>
        {
            if (_rebuildExternal is not null)
            {
                var fresh = _rebuildExternal();
                if (!fresh.Ok || fresh.Value is null)
                {
                    _job = null;
                    PreviewText = string.Empty;
                    return ServiceResult<IReadOnlyList<ReceiptDocument>>.Fail(fresh.Error ?? "The documents could not be rebuilt.");
                }
                _job = fresh.Value;
                PreviewText = Combine(_job);
                return DocumentPrintService.Select(_job, summary);
            }
            if (_rebuildDocument is not null)
            {
                var fresh = _rebuildDocument();
                if (!fresh.Ok || fresh.Value is null)
                {
                    PreviewText = string.Empty;
                    return ServiceResult<IReadOnlyList<ReceiptDocument>>.Fail(fresh.Error ?? "The bill could not be rebuilt.");
                }
                PreviewText = fresh.Value.PlainText;
                return ServiceResult<IReadOnlyList<ReceiptDocument>>.Success(new[] { fresh.Value });
            }
            return ServiceResult<IReadOnlyList<ReceiptDocument>>.Fail("Reopen this preview with a current document reader. Cached documents are not sent to Windows.");
        });
        SetStatus(printed.Ok ? "Submitted to the selected Windows queue. Check paper or PDF output; no delivery is confirmed."
            : printed.Error ?? "Windows printing did not finish.", !printed.Ok);
    }

    private void SetStatus(string text, bool isError)
    {
        StatusText = text;
        IsStatusError = isError;
    }
}
