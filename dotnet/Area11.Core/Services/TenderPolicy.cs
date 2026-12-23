using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>Shared write-side rules for tenders removed from new payment flows.</summary>
internal static class TenderPolicy
{
    public const string CardRemovedMessage =
        "Card is no longer accepted for new money movements. Choose a permitted cash or online method.";

    public static bool IsCard(string? method) =>
        string.Equals((method ?? string.Empty).Trim(), "card", StringComparison.OrdinalIgnoreCase);

    public static void RequireNoCard(params string?[] methods)
    {
        if (methods.Any(IsCard))
            throw new ValidationException(CardRemovedMessage);
    }
}
