using System.ComponentModel.DataAnnotations;

namespace Bank.Shared.Contracts;

public sealed record PendingKycItemDto(
    Guid KycId,
    Guid CustomerId,
    string FullName,
    string Email,
    string Phone,
    string AccountNumber,
    string NationalIdNumber,
    string DocumentRef,
    string Status,
    DateTime CreatedAtUtc
);

public sealed record KycDecisionRequest(
    bool Approve,
    [Required, MaxLength(500)] string ReviewNote
);

public sealed record AccountFreezeRequest(
    bool Freeze,
    [Required, MaxLength(500)] string ComplianceReason
);