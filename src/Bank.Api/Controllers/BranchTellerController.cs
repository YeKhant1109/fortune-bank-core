using Bank.Api.Data;
using Bank.Api.Services;
using Bank.Shared.Constants;
using Bank.Shared.Contracts;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bank.Api.Controllers;

[ApiController]
[Authorize(Policy = DomainConstants.Policies.BranchTeller)]
[Route(DomainConstants.Routes.BranchPrefix)]
public sealed class BranchTellerController(DbConnectionFactory db, LedgerService ledger) : ControllerBase
{
    private Guid CurrentEmployeeId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string CurrentRole => User.FindFirst("role")!.Value;

    [HttpGet("customers/lookup")]
    public async Task<ActionResult<CustomerAccountSummaryDto>> LookupCustomer([FromQuery] string query, CancellationToken ct)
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

        return result is null ? NotFound(new { error = "Customer not found." }) : Ok(result);
    }

    [HttpPost("cash/deposit")]
    public async Task<IActionResult> CashDeposit([FromBody] TellerCashOperationRequest req, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await ledger.ExecuteTellerCashOperationAsync(CurrentEmployeeId, CurrentRole, isDeposit: true, req, ip, ct);

        return result.StatusCode == 200
            ? Ok(result.Data)
            : StatusCode(result.StatusCode, new { error = result.ErrorMessage });
    }

    [HttpPost("cash/withdraw")]
    public async Task<IActionResult> CashWithdraw([FromBody] TellerCashOperationRequest req, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await ledger.ExecuteTellerCashOperationAsync(CurrentEmployeeId, CurrentRole, isDeposit: false, req, ip, ct);

        return result.StatusCode == 200
            ? Ok(result.Data)
            : StatusCode(result.StatusCode, new { error = result.ErrorMessage });
    }
}