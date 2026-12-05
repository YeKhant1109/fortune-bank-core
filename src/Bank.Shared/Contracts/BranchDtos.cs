using System.ComponentModel.DataAnnotations;

namespace Bank.Shared.Contracts;

public sealed record CustomerAccountSummaryDto(
    Guid CustomerId,
    Guid LedgerAccountId,
    string AccountNumber,
    string FullName,
    string Email,
    string Phone,
    string KycStatus,
    string AccountStatus,
    decimal Balance
);

public sealed record TellerCashOperationRequest(
    [Required, MaxLength(32)] string AccountNumber,
    [Range(typeof(decimal), "0.01", "5000000.00")] decimal Amount,
    [Required, MaxLength(200)] string Description
);

public sealed record TellerCashReceiptResponse(
    Guid JournalId,
    string ReferenceCode,
    string TxType,
    string AccountNumber,
    decimal Amount,
    decimal CustomerNewBalance,
    decimal VaultBalance,
    DateTimeOffset CreatedAtUtc
);