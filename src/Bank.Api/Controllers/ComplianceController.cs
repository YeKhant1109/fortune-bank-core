using Bank.Api.Data;
using Bank.Api.Services;
using Bank.Shared.Constants;
using Bank.Shared.Contracts;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bank.Api.Controllers;

[ApiController]
[Authorize(Policy = DomainConstants.Policies.ComplianceOfficer)]
[Route(DomainConstants.Routes.CompliancePrefix)]
public sealed class ComplianceController(
    DbConnectionFactory db,
    AuditService audit,
    CustomerTierAndDuplicateService tierService) : ControllerBase
{
    private Guid CurrentEmployeeId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string CurrentRole => User.FindFirst("role")!.Value;

    [HttpGet("kyc/pending")]
    public async Task<ActionResult<IReadOnlyList<PendingKycItemDto>>> GetPendingKyc(CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<PendingKycItemDto>(
            """
            SELECT k.id AS kyc_id, c.id AS customer_id, c.full_name, c.email, c.phone,
                   a.account_number, k.national_id_number, k.document_ref, k.status, k.created_at AS created_at_utc
            FROM kyc_verifications k
            JOIN customers c ON c.id = k.customer_id
            JOIN ledger_accounts a ON a.customer_id = c.id
            WHERE k.status = 'PENDING'
            ORDER BY k.created_at ASC;
            """)).ToList();

        return Ok(rows);
    }

    [HttpPost("kyc/{kycId:guid}/decision")]
    public async Task<IActionResult> DecideKyc(Guid kycId, [FromBody] KycDecisionRequest req, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var customerId = await conn.QuerySingleOrDefaultAsync<Guid?>(
            "SELECT customer_id FROM kyc_verifications WHERE id = @KycId AND status = 'PENDING' FOR UPDATE;",
            new { KycId = kycId }, tx);

        if (customerId is null)
        {
            await tx.RollbackAsync(ct);
            return NotFound(new { error = "Pending KYC record not found." });
        }

        var kycStatus = req.Approve ? "APPROVED" : "REJECTED";
        var accountStatus = req.Approve ? "ACTIVE" : "PENDING_KYC";

        await conn.ExecuteAsync(
            """
            UPDATE kyc_verifications
            SET status = @Status, reviewed_by_employee_id = @EmpId, review_note = @Note, reviewed_at = NOW()
            WHERE id = @KycId;

            UPDATE customers SET kyc_status = @Status WHERE id = @CustomerId;
            UPDATE ledger_accounts SET status = @AccStatus, updated_at = NOW() WHERE customer_id = @CustomerId;
            """,
            new { Status = kycStatus, EmpId = CurrentEmployeeId, Note = req.ReviewNote.Trim(), KycId = kycId, CustomerId = customerId.Value, AccStatus = accountStatus }, tx);

        if (req.Approve)
        {
            await tierService.PromoteToLevel2Async(conn, tx, customerId.Value, ct);
        }

        await audit.LogAsync(CurrentEmployeeId, CurrentRole, req.Approve ? "KYC_APPROVE" : "KYC_REJECT",
            "kyc_verifications", kycId.ToString(), HttpContext.Connection.RemoteIpAddress?.ToString(),
            new { customerId, note = req.ReviewNote.Trim() }, conn, tx);

        await tx.CommitAsync(ct);
        return Ok(new { kycId, status = kycStatus, accountStatus });
    }

    [HttpGet("accounts/lookup")]
    public async Task<ActionResult<CustomerAccountSummaryDto>> LookupAccount([FromQuery] string query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query)) return BadRequest(new { error = "Query is required." });

        await using var conn = await db.OpenConnectionAsync(ct);
        var result = await conn.QuerySingleOrDefaultAsync<CustomerAccountSummaryDto>(
            """
            SELECT c.id AS customer_id, a.id AS ledger_account_id, a.account_number,
                   c.full_name, c.email, c.phone, c.kyc_status, a.status AS account_status, a.balance
            FROM customers c
            JOIN ledger_accounts a ON a.customer_id = c.id
            WHERE a.account_number = @Q OR LOWER(c.email) = LOWER(@Q) OR c.phone = @Q;
            """,
            new { Q = query.Trim() });

        return result is null ? NotFound(new { error = "Customer account not found." }) : Ok(result);
    }

    [HttpPost("accounts/{accountNumber}/status")]
    public async Task<IActionResult> ToggleFreeze(string accountNumber, [FromBody] AccountFreezeRequest req, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var newStatus = req.Freeze ? "FROZEN" : "ACTIVE";
        var affected = await conn.ExecuteAsync(
            """
            UPDATE ledger_accounts
            SET status = @NewStatus, updated_at = NOW()
            WHERE account_number = @AccNo AND account_type = 'CUSTOMER';
            """,
            new { NewStatus = newStatus, AccNo = accountNumber.Trim() }, tx);

        if (affected == 0)
        {
            await tx.RollbackAsync(ct);
            return NotFound(new { error = "Customer account not found." });
        }

        await audit.LogAsync(CurrentEmployeeId, CurrentRole, req.Freeze ? "ACCOUNT_FREEZE" : "ACCOUNT_UNFREEZE",
            "ledger_accounts", accountNumber.Trim(), HttpContext.Connection.RemoteIpAddress?.ToString(),
            new { newStatus, reason = req.ComplianceReason.Trim() }, conn, tx);

        await tx.CommitAsync(ct);
        return Ok(new { accountNumber = accountNumber.Trim(), status = newStatus });
    }
}