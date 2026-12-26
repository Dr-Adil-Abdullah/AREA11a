using System.Text;
using Area11.Core.Models;

namespace Area11.Core.Services;

/// <summary>One source row in a read-only payment validation report.</summary>
public sealed class PaymentPlanValidationFinding
{
    public string Source { get; init; } = string.Empty;
    public string Route { get; init; } = string.Empty;
    public bool IsValid { get; init; }
    public long PartsTotalPaisa { get; init; }
    public long RemainingPaisa { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();
}

/// <summary>
/// A report over rows that a caller has already read. Building it performs no database connection,
/// migration, posting, or other write. C2 can supply rows from a read-only query without changing
/// the validation rules.
/// </summary>
public sealed class PaymentPlanValidationReport
{
    public IReadOnlyList<PaymentPlanValidationFinding> Findings { get; init; } =
        Array.Empty<PaymentPlanValidationFinding>();

    public IReadOnlyList<PaymentPlanValidationFinding> InvalidFindings =>
        Findings.Where(finding => !finding.IsValid).ToArray();

    public int InvalidCount => InvalidFindings.Count;

    public static PaymentPlanValidationReport Build(
        IEnumerable<PaymentPlanValidationRecord>? records,
        IReadOnlyCollection<string>? availableWalletIds = null)
    {
        if (records is null) throw new ArgumentNullException(nameof(records));

        var findings = records.Select((record, index) =>
        {
            var source = record is null || string.IsNullOrWhiteSpace(record.Source)
                ? "row " + (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : record.Source.Trim();
            var result = PaymentPlanValidator.Validate(record?.Plan, availableWalletIds);
            return new PaymentPlanValidationFinding
            {
                Source = source,
                Route = result.Route ?? "<unknown>",
                IsValid = result.IsValid,
                PartsTotalPaisa = result.PartsTotalPaisa,
                RemainingPaisa = result.RemainingPaisa,
                Errors = result.Errors
            };
        }).ToArray();

        return new PaymentPlanValidationReport { Findings = Array.AsReadOnly(findings) };
    }

    /// <summary>Markdown is for a read-only review artifact; it is not a posting report.</summary>
    public string ToMarkdown()
    {
        var text = new StringBuilder();
        text.AppendLine("# Payment plan validation (read-only)");
        text.AppendLine();
        text.AppendLine("Rows: " + Findings.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) +
            "; invalid: " + InvalidCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
        text.AppendLine();

        if (InvalidCount == 0)
        {
            text.AppendLine("No validation findings.");
            return text.ToString();
        }

        foreach (var finding in InvalidFindings)
        {
            text.AppendLine("## " + Escape(finding.Source));
            text.AppendLine();
            text.AppendLine("- Route: `" + Escape(finding.Route) + "`");
            text.AppendLine("- Parts total: " + finding.PartsTotalPaisa.ToString(
                System.Globalization.CultureInfo.InvariantCulture) + " paisa");
            text.AppendLine("- Remaining: " + finding.RemainingPaisa.ToString(
                System.Globalization.CultureInfo.InvariantCulture) + " paisa");
            foreach (var error in finding.Errors)
                text.AppendLine("- " + Escape(error));
            text.AppendLine();
        }

        return text.ToString();
    }

    private static string Escape(string value) =>
        (value ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Replace("|", "\\|");
}
