using System.ComponentModel.DataAnnotations;

namespace Bank.Shared.Contracts;

public sealed record CreateEmployeeRequest(
    [Required, MaxLength(80)] string Username,
    [Required, MaxLength(150)] string FullName,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required] string Role
);

public sealed record AuditLogItemDto(
    long Id,
    Guid? ActorId,
    string ActorRole,
    string Action,
    string TargetEntity,
    string? TargetId,
    string? IpAddress,
    string MetadataJson,
    DateTime CreatedAtUtc
);

public sealed record LedgerPostingLineDto(
    string AccountNumber,
    string AccountType,
    string EntryType,
    decimal Amount
);

public sealed record JournalDetailDto(
    Guid JournalId,
    string ReferenceCode,
    string TxType,
    string Description,
    Guid InitiatedByActorId,
    string ActorType,
    DateTime CreatedAtUtc,
    IReadOnlyList<LedgerPostingLineDto> Postings
);

public sealed record AccountDriftDto(
    string AccountNumber,
    string AccountType,
    decimal CachedBalance,
    decimal ComputedBalance,
    decimal Drift
);

public sealed record ReconciliationReportDto(
    decimal TotalDebits,
    decimal TotalCredits,
    decimal NetDifference,
    bool IsBalanced,
    IReadOnlyList<AccountDriftDto> Accounts
);

public sealed record EmployeeSummaryDto(
    Guid Id,
    string Username,
    string FullName,
    string Role,
    bool IsActive,
    DateTime CreatedAtUtc
);

public sealed record ToggleEmployeeStatusRequest(
    bool IsActive
);

public sealed record BranchOverviewDto(
    decimal VaultCashBalance,
    decimal TotalCustomerDeposits,
    int TotalCustomers,
    int ActiveAccounts,
    int PendingKycCount,
    int FrozenAccounts,
    long TotalJournalCount
);

public sealed record AiAccountBriefDto(
    string AccountNumber,
    string FullName,
    string AccountStatus,
    string KycStatus,
    decimal Balance
);

public sealed record AiCustomerAuditEventDto(
    string Action,
    string ActorRole,
    DateTime CreatedAtUtc
);

public sealed record AiCustomerContextDto(
    string AccountNumber,
    string FullName,
    string AccountStatus,
    string KycStatus,
    decimal Balance,
    DateTime CreatedAtUtc,
    IReadOnlyList<TransactionItemDto> RecentTransactions,
    IReadOnlyList<AiCustomerAuditEventDto> RecentAuditEvents
);

public sealed record ProfileChangeQueueItemDto(
    Guid RequestId,
    Guid CustomerId,
    string AccountNumber,
    string CurrentFullName,
    string RequestedFullName,
    string CurrentPhone,
    string RequestedPhone,
    string CurrentAddress,
    string RequestedAddress,
    string CurrentNationalId,
    string RequestedNationalId,
    string? CurrentPhotoBase64,
    string? NewPhotoBase64,
    string? NrcPhotoBase64,
    string Reason,
    string Status,
    DateTime CreatedAtUtc
);

public sealed record ReviewProfileChangeRequest(
    bool Approve,
    string ReviewNote
);

public sealed record SupportThreadSummaryDto(
    Guid CustomerId,
    string AccountNumber,
    string CustomerName,
    string LastMessage,
    DateTime LastMessageAtUtc,
    int UnreadCount
);