using Bank.Api.Security;
using Dapper;

namespace Bank.Api.Data;

public sealed class DevSeedHashUpgrader(DbConnectionFactory db, PasswordHasher hasher, ILogger<DevSeedHashUpgrader> logger)
{
    public async Task UpgradePlaceholderHashesAsync(CancellationToken ct = default)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

        var defaultPasswordHash = hasher.Hash("Password123!");
        var defaultPinHash = hasher.Hash("123456");

        var staffUpdated = await conn.ExecuteAsync(
            """
            UPDATE bank_employees
            SET password_hash = @Hash
            WHERE password_hash = 'DEV_SEED_REPLACE_PART3';
            """,
            new { Hash = defaultPasswordHash });

        var customersUpdated = await conn.ExecuteAsync(
            """
            UPDATE customers
            SET password_hash = CASE WHEN password_hash = 'DEV_SEED_REPLACE_PART3' THEN @PwdHash ELSE password_hash END,
                pin_hash      = CASE WHEN pin_hash      = 'DEV_PIN_REPLACE_PART3'  THEN @PinHash ELSE pin_hash      END
            WHERE password_hash = 'DEV_SEED_REPLACE_PART3' OR pin_hash = 'DEV_PIN_REPLACE_PART3';
            """,
            new { PwdHash = defaultPasswordHash, PinHash = defaultPinHash });

        if (staffUpdated > 0 || customersUpdated > 0)
        {
            logger.LogInformation(
                "Fortune Bank dev seeder upgraded Argon2id hashes for {Staff} employees and {Customers} customers.",
                staffUpdated, customersUpdated);
        }
    }
}