using System.Security.Cryptography;
using Bank.Api.Data;
using Bank.Api.Security;
using Bank.Api.Services;
using Bank.Shared.Constants;
using Bank.Shared.Contracts;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace Bank.Api.Controllers;

[ApiController]
[Route(DomainConstants.Routes.RetailPrefix + "/auth")]
public sealed class RetailAuthController(
    DbConnectionFactory db,
    PasswordHasher hasher,
    JwtTokenService jwt,
    RedisSecurityService redisSecurity,
    AuditService audit) : ControllerBase
{
    private sealed record CustomerAuthRow(Guid Id, string FullName, string PasswordHash, string AccountNumber);

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] CustomerRegisterRequest req, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        try
        {
            var customerId = Guid.NewGuid();
            var accountNumber = $"1000-{RandomNumberGenerator.GetInt32(1000, 9999)}";

            await conn.ExecuteAsync(
                """
                INSERT INTO customers (id, email, phone, full_name, password_hash, pin_hash, kyc_status)
                VALUES (@Id, @Email, @Phone, @FullName, @PasswordHash, @PinHash, 'PENDING');
                """,
                new
                {
                    Id = customerId,
                    Email = req.Email.Trim().ToLowerInvariant(),
                    Phone = req.Phone.Trim(),
                    FullName = req.FullName.Trim(),
                    PasswordHash = hasher.Hash(req.Password),
                    PinHash = hasher.Hash(req.Pin)
                }, tx);

            await conn.ExecuteAsync(
                """
                INSERT INTO ledger_accounts (customer_id, account_number, account_type, status, balance)
                VALUES (@CustomerId, @AccountNumber, 'CUSTOMER', 'PENDING_KYC', 0.00);
                """,
                new { CustomerId = customerId, AccountNumber = accountNumber }, tx);

            await conn.ExecuteAsync(
                """
                INSERT INTO kyc_verifications (customer_id, national_id_number, document_ref, status)
                VALUES (@CustomerId, @NationalId, @DocRef, 'PENDING');
                """,
                new { CustomerId = customerId, NationalId = req.NationalIdNumber.Trim(), DocRef = req.DocumentRef.Trim() }, tx);

            await audit.LogAsync(customerId, "RETAIL_CUSTOMER", "CUSTOMER_REGISTER", "customers", customerId.ToString(),
                HttpContext.Connection.RemoteIpAddress?.ToString(), new { accountNumber }, conn, tx);

            await tx.CommitAsync(ct);
            return Created(string.Empty, jwt.CreateRetailToken(customerId, req.FullName.Trim(), accountNumber));
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            await tx.RollbackAsync(ct);
            return Conflict(new { error = "Email, phone, or National ID is already registered." });
        }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] CustomerLoginRequest req, CancellationToken ct)
    {
        var identifier = req.EmailOrPhone.Trim().ToLowerInvariant();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        if (await redisSecurity.IsLockedOutAsync("retail_login", identifier))
            return StatusCode(429, new { error = "Account temporarily locked due to failed logins. Wait 5 minutes." });

        await using var conn = await db.OpenConnectionAsync(ct);
        var customer = await conn.QuerySingleOrDefaultAsync<CustomerAuthRow>(
            """
            SELECT c.id, c.full_name, c.password_hash, a.account_number
            FROM customers c
            JOIN ledger_accounts a ON a.customer_id = c.id
            WHERE LOWER(c.email) = @Key OR c.phone = @RawKey;
            """,
            new { Key = identifier, RawKey = req.EmailOrPhone.Trim() });

        if (customer is null || !hasher.Verify(customer.PasswordHash, req.Password))
        {
            await redisSecurity.RecordFailureAsync("retail_login", identifier);
            await audit.LogAsync(customer?.Id, "RETAIL_CUSTOMER", "LOGIN_FAILED", "customers", identifier, ip);
            return Unauthorized(new { error = "Invalid credentials." });
        }

        await redisSecurity.ClearFailuresAsync("retail_login", identifier);
        await audit.LogAsync(customer.Id, "RETAIL_CUSTOMER", "LOGIN_SUCCESS", "customers", customer.Id.ToString(), ip);

        return Ok(jwt.CreateRetailToken(customer.Id, customer.FullName, customer.AccountNumber));
    }

    [Authorize(Policy = DomainConstants.Policies.RetailCustomer)]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var jti = User.FindFirst("jti")?.Value;
        var exp = User.FindFirst("exp")?.Value;
        if (!string.IsNullOrWhiteSpace(jti) && long.TryParse(exp, out var expUnix))
            await redisSecurity.RevokeTokenAsync(jti, DateTimeOffset.FromUnixTimeSeconds(expUnix));

        return Ok(new { message = "Retail session revoked." });
    }
}