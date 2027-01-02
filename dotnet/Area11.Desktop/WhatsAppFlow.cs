using System.Diagnostics;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop;

/// <summary>
/// Portion 12: the one shared WhatsApp send-flow. Every page prepares the same PDF file (when the
/// owner keeps `whatsapp.preparePdf` on), opens the same native-app link with the same text, and
/// shows the owner how to attach the file by hand. Opening is never evidence of delivery - the
/// owner presses Send herself - and a missing app is a named error, never a silent nothing.
///
/// Portion 9 (الف, owner decision 2026-12-02): the PDF now comes from the pre-decided door - the
/// page preview of the same printable document, then «Windows / A4…» with the owner's own choice of
/// Windows printer (Microsoft Print to PDF produces an A4 file in which Urdu renders; headers, bold
/// and RTL lines included). The in-app Courier PDF writer is no longer on this path; the unique-name
/// system it uses stays untouched for internal/storage use, and the shop's text is untouched.
/// The app never claims the file was saved - the owner saves it where Windows asks, then attaches
/// it by hand; that is by design, as before.
/// </summary>
internal static class WhatsAppFlow
{
    /// <summary>
    /// When `whatsapp.preparePdf` is on, shows the print preview of the SAME document the page
    /// already built (fresh every print). The owner uses «Windows / A4…» there and picks
    /// Microsoft Print to PDF to save the A4 file; then WhatsApp opens with the text. Returns the
    /// status line the page shows; `Ok` false means WhatsApp was not opened.
    /// </summary>
    public static (bool Ok, string Message) Send(
        AppServices services,
        string? phone,
        string text,
        ReceiptDocument document,
        bool withPdf = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (TestDataRuntime.IsActive)
            return (false, "TEST DATA mode does not open WhatsApp or start an external print flow.");
        var pdfViaWindowsPrintToPdf = false;
        if (withPdf && services.WhatsApp.PreparePdfEnabled)
        {
            var captured = document; // The preview rebuilds this exact document; the receipt is immutable.
            PrintPreviewDoor.Show(services, captured,
                rebuildDocument: () => ServiceResult<ReceiptDocument>.Success(captured));
            pdfViaWindowsPrintToPdf = true;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = WhatsAppService.BuildAppLink(phone, text),
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            // The usual cause is WhatsApp Desktop not being installed: the message names the cause
            // and how to attach from the browser instead.
            return (false, "WhatsApp could not be opened (" + exception.Message + "). "
                + (pdfViaWindowsPrintToPdf
                    ? "Install WhatsApp Desktop, or copy the text above into WhatsApp Web; the A4 PDF is whatever file you saved from the preview's Windows / A4 door."
                    : "Install WhatsApp Desktop, or copy the text above into WhatsApp Web."));
        }

        return (true, "WhatsApp opened with the text. "
            + (pdfViaWindowsPrintToPdf
                ? "The A4 PDF is the file you saved from the preview's Windows / A4 door (Microsoft Print to PDF) - attach that file by hand."
                : "Press Send there."));
    }
}
