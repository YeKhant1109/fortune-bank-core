using System.ComponentModel.DataAnnotations;

namespace Bank.Shared.Contracts;

public sealed record RetailDashboardResponse(
    Guid AccountId,
    string AccountNumber,
    string FullName,
    string AccountStatus,
    string KycStatus,
    decimal Balance,
    IReadOnlyList<TransactionItemDto> RecentTransactions
);

public sealed record RecipientLookupResponse(
    string AccountNumber,
    string MaskedFullName,
    bool IsActive
);

public sealed record P2PTransferRequest(
    [Required, MaxLength(32)] string ToAccountNumber,
    [Range(typeof(decimal), "0.01", "1000000.00")] decimal Amount,
    [Required, RegularExpression(@"^\d{6}$")] string Pin,
    [MaxLength(200)] string Description = "P2P Transfer"
);

public sealed record TransferReceiptResponse(
    Guid JournalId,
    string ReferenceCode,
    string BankName,
    string TxType,
    string FromAccountNumber,
    string ToAccountNumber,
    decimal Amount,
    decimal SenderNewBalance,
    string Description,
    DateTimeOffset CreatedAtUtc
);

public sealed record TransactionItemDto(
    Guid JournalId,
    string ReferenceCode,
    string TxType,
    string EntryType,
    decimal Amount,
    string Description,
    DateTime CreatedAtUtc
);