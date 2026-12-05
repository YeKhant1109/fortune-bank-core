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
[Route(DomainConstants.Routes.AdminPrefix)]
public sealed class AdminController(DbConnectionFactory db, PasswordHasher hasher, AuditService audit) : ControllerBase
{
    private Guid CurrentEmployeeId => Guid.Parse(User.FindFirst("sub")!.Value);

    [Authorize(Policy = DomainConstants.Policies.ComplianceOfficer)] // Compliance Officer (read) + System Admin
    [HttpGet("audit-logs")]
    public async Task<ActionResult<IReadOnlyList<AuditLogItemDto>>> GetAuditLogs([FromQuery] int limit = 100, CancellationToken ct = default)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<AuditLogItemDto>(
            """
            SELECT id, actor_id, actor_role, action, target_entity, target_id, ip_address,
                   metadata::text AS metadata_json, created_at AS created_at_utc
            FROM security_audit_logs
            ORDER BY id DESC
            LIMIT @Limit;
            """,
            new { Limit = Math.Clamp(limit, 1, 500) })).ToList();

        return Ok(rows);
    }

    [Authorize(Policy = DomainConstants.Policies.ComplianceOfficer)]
    [HttpGet("journals/{journalId:guid}")]
    public async Task<ActionResult<JournalDetailDto>> GetJournalDetail(Guid journalId, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var journal = await conn.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT id, reference_code, tx_type, description, initiated_by_actor_id, actor_type, created_at FROM transaction_journals WHERE id = @Id;",
            new { Id = journalId });

        if (journal is null) return NotFound();

        var postings = (await conn.QueryAsync<LedgerPostingLineDto>(
            """
            SELECT a.account_number, a.account_type, p.entry_type, p.amount
            FROM ledger_postings p
            JOIN ledger_accounts a ON a.id = p.ledger_account_id
            WHERE p.journal_id = @Id
            ORDER BY p.entry_type DESC;
            """,
            new { Id = journalId })).ToList();

        return Ok(new JournalDetailDto(
            (Guid)journal.id, (string)journal.reference_code, (string)journal.tx_type,
            (string)journal.description, (Guid)journal.initiated_by_actor_id,
            (string)journal.actor_type, (DateTime)journal.created_at, postings));
    }

    [Authorize(Policy = DomainConstants.Policies.SystemAdmin)]
    [HttpGet("reconciliation")]
    public async Task<ActionResult<ReconciliationReportDto>> RunReconciliation(CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

        var totals = await conn.QuerySingleAsync<(decimal TotalDebits, decimal TotalCredits, decimal NetDiff)>(
            """
            SELECT
                COALESCE(SUM(CASE WHEN entry_type = 'DEBIT'  THEN amount ELSE 0 END), 0.00),
                COALESCE(SUM(CASE WHEN entry_type = 'CREDIT' THEN amount ELSE 0 END), 0.00),
                COALESCE(SUM(CASE WHEN entry_type = 'DEBIT'  THEN amount ELSE -amount END), 0.00)
            FROM ledger_postings;
            """);

        var accounts = (await conn.QueryAsync<AccountDriftDto>(
            """
            SELECT
                a.account_number,
                a.account_type,
                a.balance AS cached_balance,
                COALESCE(SUM(
                    CASE
                        WHEN a.account_type = 'SYSTEM_VAULT' AND p.entry_type = 'DEBIT'  THEN  p.amount
                        WHEN a.account_type = 'SYSTEM_VAULT' AND p.entry_type = 'CREDIT' THEN -p.amount
                        WHEN a.account_type = 'CUSTOMER'     AND p.entry_type = 'CREDIT' THEN  p.amount
                        WHEN a.account_type = 'CUSTOMER'     AND p.entry_type = 'DEBIT'  THEN -p.amount
                        ELSE 0
                    END
                ), 0.00) AS computed_balance,
                a.balance - COALESCE(SUM(
                    CASE
                        WHEN a.account_type = 'SYSTEM_VAULT' AND p.entry_type = 'DEBIT'  THEN  p.amount
                        WHEN a.account_type = 'SYSTEM_VAULT' AND p.entry_type = 'CREDIT' THEN -p.amount
                        WHEN a.account_type = 'CUSTOMER'     AND p.entry_type = 'CREDIT' THEN  p.amount
                        WHEN a.account_type = 'CUSTOMER'     AND p.entry_type = 'DEBIT'  THEN -p.amount
                        ELSE 0
                    END
                ), 0.00) AS drift
            FROM ledger_accounts a
            LEFT JOIN ledger_postings p ON p.ledger_account_id = a.id
            GROUP BY a.id, a.account_number, a.account_type, a.balance
            ORDER BY a.account_number;
            """)).ToList();

        var balanced = totals.NetDiff == 0.00m && accounts.All(a => a.Drift == 0.00m);
        return Ok(new ReconciliationReportDto(totals.TotalDebits, totals.TotalCredits, totals.NetDiff, balanced, accounts));
    }

    [Authorize(Policy = DomainConstants.Policies.SystemAdmin)]
    [HttpPost("employees")]
    public async Task<IActionResult> CreateEmployee([FromBody] CreateEmployeeRequest req, CancellationToken ct)
    {
        var allowedRoles = new[] { "BRANCH_TELLER", "COMPLIANCE_OFFICER", "SYSTEM_ADMIN" };
        if (!allowedRoles.Contains(req.Role))
            return BadRequest(new { error = "Role must be BRANCH_TELLER, COMPLIANCE_OFFICER, or SYSTEM_ADMIN." });

        await using var conn = await db.OpenConnectionAsync(ct);
        try
        {
            var empId = Guid.NewGuid();
            await conn.ExecuteAsync(
                """
                INSERT INTO bank_employees (id, username, full_name, password_hash, role, is_active)
                VALUES (@Id, @Username, @FullName, @Hash, @Role, TRUE);
                """,
                new { Id = empId, Username = req.Username.Trim().ToLowerInvariant(), FullName = req.FullName.Trim(), Hash = hasher.Hash(req.Password), Role = req.Role });

            await audit.LogAsync(CurrentEmployeeId, "SYSTEM_ADMIN", "EMPLOYEE_CREATED", "bank_employees", empId.ToString(),
                HttpContext.Connection.RemoteIpAddress?.ToString(), new { req.Username, req.Role });

            return Created(string.Empty, new { id = empId, req.Username, req.Role });
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return Conflict(new { error = "Employee username already exists." });
        }
    }

    [Authorize(Policy = DomainConstants.Policies.SystemAdmin)]
    [HttpGet("employees")]
    public async Task<ActionResult<IReadOnlyList<EmployeeSummaryDto>>> GetEmployees(CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<EmployeeSummaryDto>(
            """
            SELECT id, username, full_name, role, is_active, created_at AS created_at_utc
            FROM bank_employees
            ORDER BY created_at DESC;
            """)).ToList();

        return Ok(rows);
    }

    [Authorize(Policy = DomainConstants.Policies.SystemAdmin)]
    [HttpPost("employees/{employeeId:guid}/status")]
    public async Task<IActionResult> ToggleEmployeeStatus(
        Guid employeeId,
        [FromBody] ToggleEmployeeStatusRequest req,
        CancellationToken ct)
    {
        if (employeeId == CurrentEmployeeId && !req.IsActive)
            return BadRequest(new { error = "Safety guardrail: You cannot deactivate your own admin account." });

        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var affected = await conn.ExecuteAsync(
            "UPDATE bank_employees SET is_active = @IsActive WHERE id = @Id;",
            new { req.IsActive, Id = employeeId }, tx);

        if (affected == 0)
        {
            await tx.RollbackAsync(ct);
            return NotFound(new { error = "Employee not found." });
        }

        await audit.LogAsync(
            CurrentEmployeeId,
            "SYSTEM_ADMIN",
            req.IsActive ? "EMPLOYEE_ACTIVATED" : "EMPLOYEE_DEACTIVATED",
            "bank_employees",
            employeeId.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            new { req.IsActive },
            conn,
            tx);

        await tx.CommitAsync(ct);
        return Ok(new { employeeId, isActive = req.IsActive });
    }

    [Authorize(Policy = "AnyBranchEmployeePolicy")]
    [HttpGet("overview")]
    public async Task<ActionResult<BranchOverviewDto>> GetBranchOverview(CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

        var overview = await conn.QuerySingleAsync<BranchOverviewDto>(
            """
            SELECT
                COALESCE((SELECT balance FROM ledger_accounts WHERE account_number = @VaultNo), 0.00) AS vault_cash_balance,
                COALESCE((SELECT SUM(balance) FROM ledger_accounts WHERE account_type = 'CUSTOMER'), 0.00) AS total_customer_deposits,
                (SELECT COUNT(*) FROM customers)::int AS total_customers,
                (SELECT COUNT(*) FROM ledger_accounts WHERE account_type = 'CUSTOMER' AND status = 'ACTIVE')::int AS active_accounts,
                (SELECT COUNT(*) FROM kyc_verifications WHERE status = 'PENDING')::int AS pending_kyc_count,
                (SELECT COUNT(*) FROM ledger_accounts WHERE account_type = 'CUSTOMER' AND status = 'FROZEN')::int AS frozen_accounts,
                (SELECT COUNT(*) FROM transaction_journals)::bigint AS total_journal_count;
            """,
            new { VaultNo = DomainConstants.CashVaultAccountNumber });

        return Ok(overview);
    }

    private sealed record AiCustomerHeaderRow(
        Guid CustomerId,
        Guid AccountId,
        string AccountNumber,
        string FullName,
        string AccountStatus,
        string KycStatus,
        decimal Balance,
        DateTime CreatedAtUtc);

    [Authorize(Policy = "AnyBranchEmployeePolicy")]
    [HttpGet("ai/accounts")]
    public async Task<ActionResult<IReadOnlyList<AiAccountBriefDto>>> GetAiAccountsDirectory(CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

        // Strictly whitelisted columns: NEVER selects password_hash, pin_hash, email, phone, or national_id_number
        var rows = (await conn.QueryAsync<AiAccountBriefDto>(
            """
            SELECT a.account_number, c.full_name, a.status AS account_status, c.kyc_status, a.balance
            FROM customers c
            JOIN ledger_accounts a ON a.customer_id = c.id
            WHERE a.account_type = 'CUSTOMER'
            ORDER BY a.account_number ASC
            LIMIT 50;
            """)).ToList();

        return Ok(rows);
    }

    [Authorize(Policy = "AnyBranchEmployeePolicy")]
    [HttpGet("ai/customer-context")]
    public async Task<ActionResult<AiCustomerContextDto>> GetAiCustomerContext([FromQuery] string query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query))
            return BadRequest(new { error = "Account number or customer name is required." });

        var q = query.Trim();
        await using var conn = await db.OpenConnectionAsync(ct);

        var header = await conn.QuerySingleOrDefaultAsync<AiCustomerHeaderRow>(
            """
            SELECT c.id AS customer_id, a.id AS account_id, a.account_number,
                   c.full_name, a.status AS account_status, c.kyc_status,
                   a.balance, c.created_at AS created_at_utc
            FROM customers c
            JOIN ledger_accounts a ON a.customer_id = c.id
            WHERE a.account_type = 'CUSTOMER'
              AND (a.account_number = @ExactQ OR c.full_name ILIKE @LikeQ)
            ORDER BY a.account_number ASC
            LIMIT 1;
            """,
            new { ExactQ = q, LikeQ = $"%{q}%" });

        if (header is null)
            return NotFound(new { error = $"No customer account matched '{q}'." });

        var transactions = (await conn.QueryAsync<TransactionItemDto>(
            """
            SELECT j.id AS journal_id, j.reference_code, j.tx_type, p.entry_type, p.amount,
                   j.description, j.created_at AS created_at_utc
            FROM ledger_postings p
            JOIN transaction_journals j ON j.id = p.journal_id
            WHERE p.ledger_account_id = @AccountId
            ORDER BY j.created_at DESC
            LIMIT 10;
            """,
            new { header.AccountId })).ToList();

        // RBAC guardrail: only Compliance Officers & System Admins receive security audit events
        var role = User.FindFirst("role")?.Value ?? string.Empty;
        List<AiCustomerAuditEventDto> auditEvents = [];

        if (role is "COMPLIANCE_OFFICER" or "SYSTEM_ADMIN")
        {
            auditEvents = (await conn.QueryAsync<AiCustomerAuditEventDto>(
                """
                SELECT action, actor_role, created_at AS created_at_utc
                FROM security_audit_logs
                WHERE target_id = @CustomerIdText OR target_id = @AccountNumber
                ORDER BY id DESC
                LIMIT 10;
                """,
                new { CustomerIdText = header.CustomerId.ToString(), header.AccountNumber })).ToList();
        }

        return Ok(new AiCustomerContextDto(
            header.AccountNumber,
            header.FullName,
            header.AccountStatus,
            header.KycStatus,
            header.Balance,
            header.CreatedAtUtc,
            transactions,
            auditEvents));
    }
}