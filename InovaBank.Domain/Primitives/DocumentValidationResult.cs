namespace InovaBank.Domain.Primitives;

public enum KycVerdict
{
    Approved,
    NeedsReview,
    Rejected
}

public sealed record DocumentValidationResult(
    KycVerdict Verdict,
    string? DocumentType,
    IReadOnlyList<string> Reasons,
    string? Summary);
