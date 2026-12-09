namespace Area11.Core.Models;

/// <summary>One durable write request. Independent of any one window, PC lifetime or thread.</summary>
public sealed class OperationIdentity
{
    public string OperationId { get; set; } = string.Empty;
    public string ShopKey { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public string ContentHash { get; set; } = string.Empty;
    public string Status { get; set; } = "pending";
    public string? ResultJson { get; set; }
    public string? Note { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public string? FinishedAt { get; set; }
}

/// <summary>What the caller should do with the write it was about to perform.</summary>
public enum OperationIdentityBeginKind
{
    Proceed,
    AlreadyCommitted,
    Conflict,
    VerificationRequired,
    ResolvedAlready
}
