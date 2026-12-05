namespace Bank.Shared.Enums;

public enum EmployeeRole
{
    BRANCH_TELLER,
    COMPLIANCE_OFFICER,
    SYSTEM_ADMIN
}

public enum KycStatus
{
    PENDING,
    APPROVED,
    REJECTED
}

public enum LedgerAccountType
{
    CUSTOMER,
    SYSTEM_VAULT
}

public enum LedgerAccountStatus
{
    PENDING_KYC,
    ACTIVE,
    FROZEN
}

public enum TransactionType
{
    P2P,
    CASH_DEPOSIT,
    CASH_WITHDRAWAL
}

public enum PostingEntryType
{
    DEBIT,
    CREDIT
}

public enum ActorType
{
    CUSTOMER,
    EMPLOYEE
}