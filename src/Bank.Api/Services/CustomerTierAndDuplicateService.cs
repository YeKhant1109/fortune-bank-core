using System.Text.RegularExpressions;
using Bank.Api.Data;
using Dapper;
using Npgsql;

namespace Bank.Api.Services;

public sealed record AccountTierInfo(
    int Level,
    string LevelName,
    bool CanTransact,
    bool IsUnlimited,
    decimal SingleTransferLimit,
    decimal DailyTransferLimit,
    decimal DailyUsed,
    decimal RemainingDailyLimit,
    string[] UnlockedFeatures,
    string[] NextLevelFeatures);

public sealed partial class CustomerTierAndDuplicateService(DbConnectionFactory db)
{
    public const decimal Level1SingleLimit = 250.00m;
    public const decimal Level1DailyLimit = 500.00m;
    public const decimal Level2UnlimitedSentinel = 999_999_999.00m;

    // Matches Myanmar NRC: e.g. 12/LaMaNa(N)123456, 9/MaHaMa(C)012345, or Myanmar script ၁၂/လမန(နိုင်)၁၂၃၄၅၆
    [GeneratedRegex(@"^([1-9]|1[0-4]|[၁-၉]|၁[၀-၄])\/[A-Za-z\u1000-\u109F]{2,12}\((N|C|P|E|AC|NC|V|M|နိုင်|ဧည့်|ပြု|စ|သ)\)[0-9\u1040-\u1049]{6}$", RegexOptions.IgnoreCase)]
    private static partial Regex MyanmarNrcRegex();

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public static string NormalizeMyanmarPhone(string phone)
    {
        var digits = Regex.Replace(phone.Trim(), @"[^0-9]", "");
        if (digits.StartsWith("09", StringComparison.Ordinal))
            digits = "959" + digits[2..];
        return digits;
    }

    public static string NormalizeMyanmarNrc(string nrc) =>
        Regex.Replace(nrc.Trim(), @"\s+", "").ToUpperInvariant();

    public static bool IsValidMyanmarNrc(string nrc) =>
        !string.IsNullOrWhiteSpace(nrc) && MyanmarNrcRegex().IsMatch(NormalizeMyanmarNrc(nrc));

    public async Task<string?> ValidateIdentityUniquenessAsync(
        string? email,
        string phone,
        string? nrcNumber,
        Guid? excludeCustomerId = null,
        CancellationToken ct = default)
    {
        var excludeId = excludeCustomerId ?? Guid.Empty;

        var normPhone = NormalizeMyanmarPhone(phone);
        if (normPhone.Length < 9 || normPhone.Length > 13)
            return "Invalid Myanmar phone number format. Example: 09791234567";

        if (!string.IsNullOrWhiteSpace(nrcNumber) && !IsValidMyanmarNrc(nrcNumber))
            return "Invalid Myanmar National ID (NRC) format. Example: 12/LaMaNa(N)123456";

        await using var conn = await db.OpenConnectionAsync(ct);

        if (!string.IsNullOrWhiteSpace(email))
        {
            var emailExists = await conn.ExecuteScalarAsync<bool>(
                "SELECT EXISTS(SELECT 1 FROM customers WHERE LOWER(TRIM(email)) = @Email AND id <> @ExcludeId);",
                new { Email = NormalizeEmail(email), ExcludeId = excludeId });

            if (emailExists)
                return "This email address is already registered with another Fortune Bank account.";
        }

        var phoneExists = await conn.ExecuteScalarAsync<bool>(
            """
            SELECT EXISTS(
                SELECT 1 FROM customers
                WHERE REGEXP_REPLACE(REGEXP_REPLACE(TRIM(phone), '[^0-9]', '', 'g'), '^09', '959') = @Phone
                  AND id <> @ExcludeId
            );
            """,
            new { Phone = normPhone, ExcludeId = excludeId });

        if (phoneExists)
            return "This phone number is already registered with another Fortune Bank account.";

        if (!string.IsNullOrWhiteSpace(nrcNumber))
        {
            var nrcExists = await conn.ExecuteScalarAsync<bool>(
                """
                SELECT EXISTS(
                    SELECT 1 FROM kyc_verifications
                    WHERE UPPER(REGEXP_REPLACE(TRIM(national_id_number), '\s+', '', 'g')) = @Nrc
                      AND customer_id <> @ExcludeId
                );
                """,
                new { Nrc = NormalizeMyanmarNrc(nrcNumber), ExcludeId = excludeId });

            if (nrcExists)
                return "This Myanmar National ID (NRC) is already registered. Only one account per NRC is permitted.";
        }

        return null;
    }

    public async Task<AccountTierInfo> GetCustomerTierAsync(Guid customerId, CancellationToken ct = default)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

        var row = await conn.QuerySingleAsync<(int Level, string KycStatus, string AccountStatus, decimal DailyLimit, decimal SingleLimit)>(
            """
            SELECT c.account_level,
                   COALESCE(c.kyc_status, 'PENDING') AS kyc_status,
                   COALESCE(la.status, 'PENDING_KYC') AS account_status,
                   c.daily_transfer_limit,
                   c.single_transfer_limit
            FROM customers c
            LEFT JOIN ledger_accounts la ON la.customer_id = c.id AND la.account_type = 'CUSTOMER'
            WHERE c.id = @CustomerId;
            """,
            new { CustomerId = customerId });

        var isKycApproved = row.KycStatus.Equals("APPROVED", StringComparison.OrdinalIgnoreCase)
                            && row.AccountStatus.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase);

        // Enforce Level 0 if KYC is not approved or account is not ACTIVE
        var effectiveLevel = !isKycApproved ? 0 : Math.Clamp(row.Level, 1, 2);

        var dailyUsed = await conn.ExecuteScalarAsync<decimal>(
            """
            SELECT COALESCE(SUM(lp.amount), 0)
            FROM ledger_postings lp
            JOIN ledger_accounts la ON la.id = lp.ledger_account_id
            JOIN transaction_journals tj ON tj.id = lp.journal_id
            WHERE la.customer_id = @CustomerId
              AND lp.entry_type = 'DEBIT'
              AND tj.created_at >= DATE_TRUNC('day', NOW() AT TIME ZONE 'UTC');
            """,
            new { CustomerId = customerId });

        // Level 0: Pending KYC — Cannot use banking transactions at all
        if (effectiveLevel == 0)
        {
            return new AccountTierInfo(
                Level: 0,
                LevelName: "Pending KYC • Locked",
                CanTransact: false,
                IsUnlimited: false,
                SingleTransferLimit: 0m,
                DailyTransferLimit: 0m,
                DailyUsed: dailyUsed,
                RemainingDailyLimit: 0m,
                UnlockedFeatures: [
                    "View Profile & Submit KYC Documents",
                    "Contact Live Branch Support"
                ],
                NextLevelFeatures: [
                    "Complete KYC to unlock Level 1:",
                    "• P2P & QR Transfers ($250/tx, $500/day)",
                    "• Mobile Top-Up & Utility Bill Payments"
                ]);
        }

        // Level 2: Unlimited — No single or daily transfer limits
        if (effectiveLevel >= 2)
        {
            return new AccountTierInfo(
                Level: 2,
                LevelName: "Level 2 • Unlimited",
                CanTransact: true,
                IsUnlimited: true,
                SingleTransferLimit: 0m,
                DailyTransferLimit: 0m,
                DailyUsed: dailyUsed,
                RemainingDailyLimit: 0m,
                UnlockedFeatures: [
                    "No Single Transfer Limit (Unlimited)",
                    "No Daily Transfer Limit (Unlimited)",
                    "All Myanmar Billers, Gift Cards & QR Pay",
                    "Priority Live Support & Zero P2P Fees"
                ],
                NextLevelFeatures: ["Maximum tier unlocked — No limits"]);
        }

        // Level 1: Limited
        var singleLimit = row.SingleLimit > 0m ? row.SingleLimit : Level1SingleLimit;
        var dailyLimit = row.DailyLimit > 0m ? row.DailyLimit : Level1DailyLimit;
        var remaining = Math.Max(0m, dailyLimit - dailyUsed);

        return new AccountTierInfo(
            Level: 1,
            LevelName: "Level 1 • Limited",
            CanTransact: true,
            IsUnlimited: false,
            SingleTransferLimit: singleLimit,
            DailyTransferLimit: dailyLimit,
            DailyUsed: dailyUsed,
            RemainingDailyLimit: remaining,
            UnlockedFeatures: [
                $"P2P & QR Transfers (up to ${singleLimit:N2}/tx)",
                $"Daily Outgoing Limit: ${dailyLimit:N2}",
                "Mobile Top-Up, Utility Bills & Gift Cards"
            ],
            NextLevelFeatures: [
                "Upgrade to Level 2 for Unlimited Banking:",
                "• Remove Single Transfer Limit",
                "• Remove Daily Transfer Limit",
                "• Priority Branch Support"
            ]);
    }

    public async Task<string?> CheckTransferLimitAsync(Guid customerId, decimal amount, CancellationToken ct = default)
    {
        var tier = await GetCustomerTierAsync(customerId, ct);

        // Level 0: Pending KYC cannot use transfers or bills at all
        if (tier.Level == 0 || !tier.CanTransact)
        {
            return "Account is Pending KYC (Locked). Outgoing transfers and payments are disabled until branch KYC verification is approved.";
        }

        // Level 2: No limits
        if (tier.Level >= 2 || tier.IsUnlimited)
        {
            return null;
        }

        // Level 1: Enforce single and daily limits
        if (amount > tier.SingleTransferLimit)
        {
            return $"Level 1 single transfer limit is ${tier.SingleTransferLimit:N2}. Request a Level 2 upgrade for unlimited transfers.";
        }

        if (tier.DailyUsed + amount > tier.DailyTransferLimit)
        {
            return $"Exceeds Level 1 daily limit (${tier.DailyTransferLimit:N2}/day, remaining: ${tier.RemainingDailyLimit:N2}). Upgrade to Level 2 for no limits.";
        }

        return null;
    }

    /// <summary>
    /// Called on initial KYC approval: unlocks Pending KYC (Level 0) -> Level 1 (Limited).
    /// </summary>
    public async Task PromoteToLevel1Async(NpgsqlConnection conn, NpgsqlTransaction tx, Guid customerId, CancellationToken ct = default)
    {
        await conn.ExecuteAsync(
            """
            UPDATE customers
            SET account_level = GREATEST(account_level, 1),
                daily_transfer_limit = CASE WHEN account_level >= 2 THEN @Unlimited ELSE @DailyLimit END,
                single_transfer_limit = CASE WHEN account_level >= 2 THEN @Unlimited ELSE @SingleLimit END
            WHERE id = @CustomerId;
            """,
            new
            {
                CustomerId = customerId,
                DailyLimit = Level1DailyLimit,
                SingleLimit = Level1SingleLimit,
                Unlimited = Level2UnlimitedSentinel
            },
            tx);
    }

    /// <summary>
    /// Called by Branch Compliance/Admin: upgrades Level 1 -> Level 2 (No Limits).
    /// </summary>
    public async Task PromoteToLevel2Async(NpgsqlConnection conn, NpgsqlTransaction tx, Guid customerId, CancellationToken ct = default)
    {
        await conn.ExecuteAsync(
            """
            UPDATE customers
            SET account_level = 2,
                daily_transfer_limit = @Unlimited,
                single_transfer_limit = @Unlimited
            WHERE id = @CustomerId;
            """,
            new { CustomerId = customerId, Unlimited = Level2UnlimitedSentinel },
            tx);
    }

    /// <summary>
    /// Locks an account back to Level 0 when KYC is rejected or pending re-verification.
    /// </summary>
    public async Task SetPendingKycLevel0Async(NpgsqlConnection conn, NpgsqlTransaction tx, Guid customerId, CancellationToken ct = default)
    {
        await conn.ExecuteAsync(
            """
            UPDATE customers
            SET account_level = 0,
                daily_transfer_limit = 0.00,
                single_transfer_limit = 0.00
            WHERE id = @CustomerId;
            """,
            new { CustomerId = customerId },
            tx);
    }
}