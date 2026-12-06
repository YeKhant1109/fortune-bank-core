namespace Bank.Shared.Constants;

public static class DomainConstants
{
    public const string BankBrandName = "Fortune Bank";
    public const string BankShortCode = "FTB";
    public const string CashVaultAccountNumber = "GL-CASH-VAULT-001";
    public const string BillerPoolAccountNumber = "GL-BILLER-POOL-001";
    public const string IdempotencyHeaderName = "Idempotency-Key";

    public static class Policies
    {
        public const string RetailCustomer = "RetailCustomerPolicy";
        public const string BranchTeller = "BranchTellerPolicy";
        public const string ComplianceOfficer = "ComplianceOfficerPolicy";
        public const string SystemAdmin = "SystemAdminPolicy";
    }

    public static class Routes
    {
        public const string RetailPrefix = "api/v1/retail";
        public const string BranchPrefix = "api/v1/branch";
        public const string CompliancePrefix = "api/v1/compliance";
        public const string AdminPrefix = "api/v1/admin";
    }
}