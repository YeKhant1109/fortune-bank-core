using System.Text.RegularExpressions;
using Bank.Api.Data;
using Dapper;
using Npgsql;

namespace Bank.Api.Services;

public sealed record AccountTierInfo(
    int Level,
    string LevelName,
    decimal SingleTransferLimit,
    decimal DailyTransferLimit,
    decimal DailyUsed,
    decimal RemainingDailyLimit,
    string[] UnlockedFeatures,
    string[] NextLevelFeatures);

public sealed partial class CustomerTierAndDuplicateService(DbConnectionFactory db)
{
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

    /// <summary>
    /// Validates Myanmar NRC format and blocks duplicate Email, Phone, or NRC across accounts.
    /// Pass excludeCustomerId when checking a profile change for an existing customer.
    /// </summary>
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

        var row = await conn.QuerySingleAsync<(int Level, decimal DailyLimit, decimal SingleLimit)>(
            """
            SELECT account_level, daily_transfer_limit, single_transfer_limit
            FROM customers
            WHERE id = @CustomerId;
            """,
            new { CustomerId = customerId });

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

        var remaining = Math.Max(0m, row.DailyLimit - dailyUsed);

        return row.Level >= 2
            ? new AccountTierInfo(
                Level: 2,
                LevelName: "Level 2 • KYC Verified",
                SingleTransferLimit: row.SingleLimit,
                DailyTransferLimit: row.DailyLimit,
                DailyUsed: dailyUsed,
                RemainingDailyLimit: remaining,
                UnlockedFeatures: [
                    "P2P & QR Instant Transfers (up to $10,000/tx)",
                    "Daily Outgoing Limit: $25,000.00",
                    "All Myanmar Utility & Telecom Billers",
                    "Priority Live Support & Zero P2P Fees"
                ],
                NextLevelFeatures: ["Maximum tier unlocked"])
            : new AccountTierInfo(
                Level: 1,
                LevelName: "Level 1 • Basic Account",
                SingleTransferLimit: row.SingleLimit,
                DailyTransferLimit: row.DailyLimit,
                DailyUsed: dailyUsed,
                RemainingDailyLimit: remaining,
                UnlockedFeatures: [
                    "P2P & QR Transfers (up to $250/tx)",
                    "Daily Outgoing Limit: $500.00",
                    "Basic Mobile Top-Up & Bill Pay"
                ],
                NextLevelFeatures: [
                    "Verify KYC to unlock Level 2:",
                    "• Single Transfer Limit: $250 → $10,000",
                    "• Daily Transfer Limit: $500 → $25,000",
                    "• Priority Live Support Badge"
                ]);
    }

    public async Task<string?> CheckTransferLimitAsync(Guid customerId, decimal amount, CancellationToken ct = default)
    {
        var tier = await GetCustomerTierAsync(customerId, ct);

        if (amount > tier.SingleTransferLimit)
        {
            return tier.Level == 1
                ? $"Level 1 single transfer limit is ${tier.SingleTransferLimit:F2}. Complete KYC verification to upgrade to Level 2 ($10,000/tx)."
                : $"Transfer exceeds your Level 2 single transaction limit of ${tier.SingleTransferLimit:F2}.";
        }

        if (tier.DailyUsed + amount > tier.DailyTransferLimit)
        {
            return tier.Level == 1
                ? $"Exceeds Level 1 daily limit (${tier.DailyTransferLimit:F2}/day, remaining: ${tier.RemainingDailyLimit:F2}). Verify KYC to upgrade to Level 2 ($25,000/day)."
                : $"Exceeds Level 2 daily limit (${tier.DailyTransferLimit:F2}/day, remaining: ${tier.RemainingDailyLimit:F2}).";
        }

        return null;
    }

    public async Task PromoteToLevel2Async(NpgsqlConnection conn, NpgsqlTransaction tx, Guid customerId, CancellationToken ct = default)
    {
        await conn.ExecuteAsync(
            """
            UPDATE customers
            SET account_level = 2,
                daily_transfer_limit = 25000.00,
                single_transfer_limit = 10000.00
            WHERE id = @CustomerId;
            """,
            new { CustomerId = customerId },
            tx);
    }
}