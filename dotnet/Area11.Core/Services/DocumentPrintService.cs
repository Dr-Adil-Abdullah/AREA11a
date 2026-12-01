using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>Read-only Windows-page handoff. Modal selection precedes fresh authorization/data.
/// No cached-document fallback, printer fallback, posting or export-file creation.</summary>
public static class DocumentPrintService
{
    public static ServiceResult Print(Func<bool?> choosePrinter, Func<bool> authorize,
        Func<ServiceResult<IReadOnlyList<ReceiptDocument>>> rebuild,
        Action<IReadOnlyList<ReceiptDocument>> submit)
    {
        try
        {
            if (!authorize()) return ServiceResult.Fail("Sign in again before printing.");
            if (choosePrinter() != true) return ServiceResult.Fail("Cancelled. Nothing was printed.");
            if (!authorize()) return ServiceResult.Fail("The session changed. Nothing was printed.");
            var fresh = rebuild(); // Includes current module access and, for statements, fresh period consent.
            if (!fresh.Ok || fresh.Value is null)
                return ServiceResult.Fail(fresh.Error ?? "The document could not be prepared. Nothing was printed.");
            if (fresh.Value.Count == 0 || fresh.Value.Any(document => document is null || document.Lines.Count == 0))
                return ServiceResult.Fail("There is nothing to print.");
            if (!authorize()) return ServiceResult.Fail("The session changed. Nothing was printed.");
            submit(fresh.Value);
            return ServiceResult.Success(); // Submitted to Windows, not evidence of physical paper or PDF delivery.
        }
        catch (Exception)
        {
            return ServiceResult.Fail("Windows printing did not finish. Check the selected queue before retrying; do not save the bill again.");
        }
    }

    /// <summary>Only the chosen bulk shape; no accidental summary + full-detail duplication.</summary>
    public static ServiceResult<IReadOnlyList<ReceiptDocument>> Select(BulkPrintJob job, bool summary)
    {
        if (job.Documents.Count == 0) return ServiceResult<IReadOnlyList<ReceiptDocument>>.Fail("There is nothing to print.");
        if (summary)
            return job.Summary is null
                ? ServiceResult<IReadOnlyList<ReceiptDocument>>.Fail("The A4 summary is missing. Nothing was printed.")
                : ServiceResult<IReadOnlyList<ReceiptDocument>>.Success(new[] { job.Summary });
        return ServiceResult<IReadOnlyList<ReceiptDocument>>.Success(job.Documents.ToArray());
    }
}
