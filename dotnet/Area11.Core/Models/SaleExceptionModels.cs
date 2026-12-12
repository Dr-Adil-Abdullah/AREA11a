using Area11.Core.Utils;
using System.Globalization;

namespace Area11.Core.Models;

/// <summary>One active or historic dispute attached to its original sale.</summary>
public sealed class SaleDisputeRow
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public string SaleCode { get; set; } = string.Empty;
    public string Customer { get; set; } = string.Empty;
    public long SaleAmountPaisa { get; set; }
    public int? SaleUserId { get; set; }
    public string ReasonCode { get; set; } = string.Empty;
    public string ReasonText { get; set; } = string.Empty;
    public string RaisedByName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public int AgeDays { get; set; }
    public bool IsOpen { get; set; }
    public bool HasEscalation { get; set; }
    public string LatestOutcome { get; set; } = string.Empty;
    public bool NeedsDailyOwnerReminder => IsOpen && AgeDays >= 7;
    public bool IsProminentException => IsOpen && AgeDays >= 15;
    public bool RequiresDualApproval => IsOpen && AgeDays >= 30;
    public string AmountLabel => Money.Format(SaleAmountPaisa);
    public string AgeLabel => AgeDays == 0 ? "Today" : AgeDays.ToString(CultureInfo.InvariantCulture)
        + (AgeDays == 1 ? " day" : " days");
    public string AgingNotice => !IsOpen ? "Resolved" : AgeDays >= 30
        ? "30+ days · Owner + Supervisor approval required"
        : AgeDays >= 15 ? "15+ days · prominent exception"
        : AgeDays >= 7 ? "7+ days · daily Owner reminder" : "Open";
}

/// <summary>An append-only note or evidence description attached to a dispute.</summary>
public sealed class SaleDisputeNote
{
    public int Id { get; set; }
    public int DisputeId { get; set; }
    public string Kind { get; set; } = "note";
    public string Body { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string KindLabel => Kind == "evidence" ? "Evidence" : "Note";
}

/// <summary>One exception-report line. It is a projection over immutable linked events.</summary>
public sealed class SaleExceptionReportRow
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public string SaleCode { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string EventLabel { get; set; } = string.Empty;
    public string ActorName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public int AgeDays { get; set; }
    public bool IsProminent { get; set; }
    public string WhenLabel => CreatedAt.Length >= 16 ? CreatedAt[..16] : CreatedAt;
}

/// <summary>One durable void request with approvals derived from append-only approval rows.</summary>
public sealed class SaleVoidRequestRow
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public string SaleCode { get; set; } = string.Empty;
    public string ApprovalMode { get; set; } = string.Empty;
    public string SourceClass { get; set; } = string.Empty;
    public long AmountPaisa { get; set; }
    public int? SaleUserId { get; set; }
    public int RequestedById { get; set; }
    public string ReasonCode { get; set; } = string.Empty;
    public string ReasonText { get; set; } = string.Empty;
    public string RequestedByName { get; set; } = string.Empty;
    public string RequestedAt { get; set; } = string.Empty;
    public bool OwnerApproved { get; set; }
    public bool SupervisorApproved { get; set; }
    public bool IsComplete { get; set; }
    public string ResultKind { get; set; } = string.Empty;
    public string ResultCode { get; set; } = string.Empty;
    public string AmountLabel => Money.Format(AmountPaisa);
    public string ApprovalLabel => IsComplete ? ResultKind == "void" ? "VOID" : "REVERSED"
        : ApprovalMode switch
        {
            "same" => SupervisorApproved ? "Approved" : "Supervisor approval needed",
            "large" => "Owner " + (OwnerApproved ? "✓" : "pending") + " · Supervisor "
                + (SupervisorApproved ? "✓" : "pending"),
            _ => OwnerApproved ? "Owner approved" : "Owner approval needed"
        };
}

/// <summary>Saved response for request/approval replay. Existing decisions are returned, never repeated.</summary>
public sealed class SaleVoidActionResult
{
    public int RequestId { get; set; }
    public int SaleId { get; set; }
    public bool IsFinalized { get; set; }
    public bool IsReplay { get; set; }
    public string ResultKind { get; set; } = string.Empty;
    public string ResultCode { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

/// <summary>A dispute and its notes as one read model; no mutable status is stored on the sale.</summary>
public sealed class SaleDisputeDetail
{
    public SaleDisputeRow Dispute { get; set; } = new();
    public List<SaleDisputeNote> Notes { get; } = new();
    public List<SaleDisputeApprovalRow> Approvals { get; } = new();
    public List<SaleDisputeResolutionRow> Resolutions { get; } = new();
}

/// <summary>One separately recorded approval in the aged-dispute resolution path.</summary>
public sealed class SaleDisputeApprovalRow
{
    public int Id { get; set; }
    public int DisputeId { get; set; }
    public string ApprovalRole { get; set; } = string.Empty;
    public string ApprovedByName { get; set; } = string.Empty;
    public string ApprovedAt { get; set; } = string.Empty;
    public string ApprovalLabel => ApprovalRole == "supervisor"
        ? "Supervisor approved"
        : ApprovalRole + " approved";
}

/// <summary>One resolution or escalation. An escalation remains open by design.</summary>
public sealed class SaleDisputeResolutionRow
{
    public int Id { get; set; }
    public int DisputeId { get; set; }
    public string Outcome { get; set; } = string.Empty;
    public long AmountPaisa { get; set; }
    public string ReasonText { get; set; } = string.Empty;
    public string ResolvedByName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string OutcomeLabel => Outcome switch
    {
        "voided" => "Voided / reversed",
        "valid" => "Bill upheld",
        "writeoff" => "Khata write-off",
        "escalated" => "Escalated · still open",
        _ => Outcome
    };
    public string AmountLabel => AmountPaisa > 0 ? Money.Format(AmountPaisa) : string.Empty;
}
