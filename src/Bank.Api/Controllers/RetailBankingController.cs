using Bank.Api.Data;
using Bank.Api.Services;
using Bank.Shared.Constants;
using Bank.Shared.Contracts;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bank.Api.Controllers;

[ApiController]
[Authorize(Policy = DomainConstants.Policies.RetailCustomer)]
[Route(DomainConstants.Routes.RetailPrefix)]
public sealed class RetailBankingController(DbConnectionFactory db, LedgerService ledger) : ControllerBase
{
    private Guid CurrentCustomerId => Guid.Parse(User.FindFirst("sub")!.Value);

    [HttpGet("dashboard")]
    public async Task<ActionResult<RetailDashboardResponse>> GetDashboard(CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

        var summary = await conn.QuerySingleOrDefaultAsync<dynamic>(
            """
            SELECT a.id AS account_id, a.account_number, c.full_name, a.status AS account_status, c.kyc_status, a.balance
            FROM ledger_accounts a
            JOIN customers c ON c.id = a.customer_id
            WHERE c.id = @CustomerId;
            """,
            new { CustomerId = CurrentCustomerId });

        if (summary is null) return NotFound();

        var recent = (await conn.QueryAsync<TransactionItemDto>(
            """
            SELECT j.id AS journal_id, j.reference_code, j.tx_type, p.entry_type, p.amount, j.description, j.created_at AS created_at_utc
            FROM ledger_postings p
            JOIN transaction_journals j ON j.id = p.journal_id
            WHERE p.ledger_account_id = @AccountId
            ORDER BY j.created_at DESC
            LIMIT 5;
            """,
            new { AccountId = (Guid)summary.account_id })).ToList();

        return Ok(new RetailDashboardResponse(
            (Guid)summary.account_id,
            (string)summary.account_number,
            (string)summary.full_name,
            (string)summary.account_status,
            (string)summary.kyc_status,
            (decimal)summary.balance,
            recent));
    }

    [HttpGet("lookup/{accountNumber}")]
    public async Task<ActionResult<RecipientLookupResponse>> LookupRecipient(string accountNumber, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<(string AccountNumber, string FullName, string Status)>(
            """
            SELECT a.account_number, c.full_name, a.status
            FROM ledger_accounts a
            JOIN customers c ON c.id = a.customer_id
            WHERE a.account_number = @AccNo AND a.account_type = 'CUSTOMER';
            """,
            new { AccNo = accountNumber.Trim() });

        if (row == default) return NotFound(new { error = "Account not found." });

        var parts = row.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var masked = parts.Length > 1 ? $"{parts[0]} {parts[1][0]}***" : $"{parts[0][0]}***";

        return Ok(new RecipientLookupResponse(row.AccountNumber, masked, row.Status == "ACTIVE"));
    }

    [HttpPost("transfers")]
    public async Task<IActionResult> Transfer([FromBody] P2PTransferRequest req, CancellationToken ct)
    {
        var idempotencyKey = Request.Headers[DomainConstants.IdempotencyHeaderName].FirstOrDefault() ?? string.Empty;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var result = await ledger.ExecuteP2PTransferAsync(CurrentCustomerId, idempotencyKey, req, ip, ct);

        if (result.RawJson is not null)
            return new ContentResult { StatusCode = result.StatusCode, Content = result.RawJson, ContentType = "application/json" };

        return result.StatusCode == 200
            ? Ok(result.Data)
            : StatusCode(result.StatusCode, new { error = result.ErrorMessage });
    }

    [HttpGet("transactions")]
    public async Task<ActionResult<IReadOnlyList<TransactionItemDto>>> GetTransactions(CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var items = (await conn.QueryAsync<TransactionItemDto>(
            """
            SELECT j.id AS journal_id, j.reference_code, j.tx_type, p.entry_type, p.amount, j.description, j.created_at AS created_at_utc
            FROM ledger_postings p
            JOIN ledger_accounts a ON a.id = p.ledger_account_id
            JOIN transaction_journals j ON j.id = p.journal_id
            WHERE a.customer_id = @CustomerId
            ORDER BY j.created_at DESC
            LIMIT 100;
            """,
            new { CustomerId = CurrentCustomerId })).ToList();

        return Ok(items);
    }
}