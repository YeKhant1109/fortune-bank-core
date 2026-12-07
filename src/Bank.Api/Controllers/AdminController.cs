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

    [Authorize(Policy = "AnyBranchEmployeePolicy")]
    [HttpGet("profile-requests/pending")]
    public async Task<ActionResult<IReadOnlyList<ProfileChangeQueueItemDto>>> GetPendingProfileRequests(CancellationToken ct)
    {
        var role = User.FindFirst("role")?.Value ?? string.Empty;
        if (role is not ("COMPLIANCE_OFFICER" or "SYSTEM_ADMIN"))
            return Forbid();

        await using var conn = await db.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<ProfileChangeQueueItemDto>(
            """
            SELECT r.id AS request_id,
                   r.customer_id,
                   r.account_number,
                   c.full_name AS current_full_name,
                   r.requested_full_name,
                   c.phone AS current_phone,
                   r.requested_phone,
                   c.address AS current_address,
                   r.requested_address,
                   COALESCE((SELECT national_id_number FROM kyc_verifications WHERE customer_id = c.id LIMIT 1), 'N/A') AS current_national_id,
                   r.requested_national_id,
                   c.profile_photo_base64 AS current_photo_base64,
                   r.new_photo_base64,
                   r.nrc_photo_base64,
                   r.reason,
                   r.status,
                   r.created_at AS created_at_utc
            FROM profile_change_requests r
            JOIN customers c ON c.id = r.customer_id
            WHERE r.status = 'PENDING'
            ORDER BY r.created_at ASC;
            """)).ToList();

        return Ok(rows);
    }

    [Authorize(Policy = "AnyBranchEmployeePolicy")]
    [HttpPost("profile-requests/{requestId:guid}/review")]
    public async Task<IActionResult> ReviewProfileRequest(
        Guid requestId,
        [FromBody] ReviewProfileChangeRequest req,
        CancellationToken ct)
    {
        var role = User.FindFirst("role")?.Value ?? string.Empty;
        if (role is not ("COMPLIANCE_OFFICER" or "SYSTEM_ADMIN"))
            return Forbid();

        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var item = await conn.QuerySingleOrDefaultAsync<ProfileChangeQueueItemDto>(
            """
            SELECT id AS request_id, customer_id, account_number,
                   '' AS current_full_name, requested_full_name,
                   '' AS current_phone, requested_phone,
                   '' AS current_address, requested_address,
                   '' AS current_national_id, requested_national_id,
                   NULL AS current_photo_base64, new_photo_base64, nrc_photo_base64,
                   reason, status, created_at AS created_at_utc
            FROM profile_change_requests
            WHERE id = @RequestId AND status = 'PENDING'
            FOR UPDATE;
            """,
            new { RequestId = requestId }, tx);

        if (item is null)
        {
            await tx.RollbackAsync(ct);
            return NotFound(new { error = "Pending profile change request not found." });
        }

        if (req.Approve)
        {
            await conn.ExecuteAsync(
                """
                UPDATE customers
                SET full_name = @FullName,
                    phone = @Phone,
                    address = @Address,
                    profile_photo_base64 = COALESCE(@NewPhoto, profile_photo_base64),
                    kyc_status = 'APPROVED'
                WHERE id = @CustomerId;
                """,
                new
                {
                    FullName = item.RequestedFullName,
                    Phone = item.RequestedPhone,
                    Address = item.RequestedAddress,
                    NewPhoto = item.NewPhotoBase64,
                    item.CustomerId
                }, tx);

            // Keep latest NRC number synced in kyc_verifications
            await conn.ExecuteAsync(
                """
                UPDATE kyc_verifications
                SET national_id_number = COALESCE(NULLIF(@Nrc, ''), national_id_number),
                    status = 'APPROVED',
                    reviewed_at = NOW(),
                    reviewed_by_employee_id = @EmpId,
                    review_note = COALESCE(@Note, review_note)
                WHERE customer_id = @CustomerId;
                """,
                new
                {
                    Nrc = item.RequestedNationalId,
                    EmpId = CurrentEmployeeId,
                    Note = req.ReviewNote,
                    item.CustomerId
                }, tx);

            // Restore account to ACTIVE if it was waiting on re-KYC
            await conn.ExecuteAsync(
                "UPDATE ledger_accounts SET status = 'ACTIVE' WHERE customer_id = @CustomerId AND status = 'PENDING_KYC';",
                new { item.CustomerId }, tx);
        }
        else
        {
            // Rejected: keep original profile intact and restore account to ACTIVE if previously approved
            await conn.ExecuteAsync(
                "UPDATE customers SET kyc_status = 'APPROVED' WHERE id = @CustomerId AND kyc_status = 'PENDING';",
                new { item.CustomerId }, tx);

            await conn.ExecuteAsync(
                "UPDATE ledger_accounts SET status = 'ACTIVE' WHERE customer_id = @CustomerId AND status = 'PENDING_KYC';",
                new { item.CustomerId }, tx);
        }

        var nextStatus = req.Approve ? "APPROVED" : "REJECTED";
        await conn.ExecuteAsync(
            """
            UPDATE profile_change_requests
            SET status = @Status, review_note = @Note, reviewed_by = @EmpId, reviewed_at = NOW()
            WHERE id = @RequestId;
            """,
            new { Status = nextStatus, Note = req.ReviewNote, EmpId = CurrentEmployeeId, RequestId = requestId }, tx);

        await audit.LogAsync(
            CurrentEmployeeId, role,
            req.Approve ? "PROFILE_REVERIFICATION_APPROVED" : "PROFILE_REVERIFICATION_REJECTED",
            "profile_change_requests", requestId.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            new { item.AccountNumber, nextStatus, req.ReviewNote }, conn, tx);

        await tx.CommitAsync(ct);
        return Ok(new { requestId, status = nextStatus });
    }

    [Authorize(Policy = "AnyBranchEmployeePolicy")]
    [HttpGet("support/threads")]
    public async Task<ActionResult<IReadOnlyList<SupportThreadSummaryDto>>> GetSupportThreads(CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

        var threads = (await conn.QueryAsync<SupportThreadSummaryDto>(
            """
            SELECT c.id AS customer_id,
                   a.account_number,
                   c.full_name AS customer_name,
                   (SELECT m.message_text FROM support_messages m WHERE m.customer_id = c.id ORDER BY m.created_at DESC LIMIT 1) AS last_message,
                   (SELECT m.created_at FROM support_messages m WHERE m.customer_id = c.id ORDER BY m.created_at DESC LIMIT 1) AS last_message_at_utc,
                   (SELECT COUNT(*)::int FROM support_messages m WHERE m.customer_id = c.id AND m.sender_type = 'CUSTOMER' AND m.is_read_by_agent = FALSE) AS unread_count
            FROM customers c
            JOIN ledger_accounts a ON a.customer_id = c.id AND a.account_type = 'CUSTOMER'
            WHERE EXISTS (SELECT 1 FROM support_messages m WHERE m.customer_id = c.id)
            ORDER BY last_message_at_utc DESC;
            """)).ToList();

        return Ok(threads);
    }

    [Authorize(Policy = "AnyBranchEmployeePolicy")]
    [HttpGet("support/threads/{customerId:guid}/messages")]
    public async Task<ActionResult<IReadOnlyList<SupportMessageDto>>> GetCustomerSupportMessages(
        Guid customerId,
        CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

        await conn.ExecuteAsync(
            "UPDATE support_messages SET is_read_by_agent = TRUE WHERE customer_id = @CustomerId AND sender_type = 'CUSTOMER' AND is_read_by_agent = FALSE;",
            new { CustomerId = customerId });

        var messages = (await conn.QueryAsync<SupportMessageDto>(
            """
            SELECT id, customer_id, sender_type, sender_name, message_text, created_at AS created_at_utc
            FROM support_messages
            WHERE customer_id = @CustomerId
            ORDER BY created_at ASC
            LIMIT 200;
            """,
            new { CustomerId = customerId })).ToList();

        return Ok(messages);
    }

    [Authorize(Policy = "AnyBranchEmployeePolicy")]
    [HttpPost("support/threads/{customerId:guid}/messages")]
    public async Task<ActionResult<SupportMessageDto>> ReplyCustomerSupport(
        Guid customerId,
        [FromBody] SendSupportMessageRequest req,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.MessageText))
            return BadRequest(new { error = "Reply cannot be empty." });

        var agentName = User.FindFirst("name")?.Value
                        ?? User.FindFirst("unique_name")?.Value
                        ?? $"Fortune Support ({User.FindFirst("role")?.Value ?? "STAFF"})";

        await using var conn = await db.OpenConnectionAsync(ct);
        var saved = await conn.QuerySingleAsync<SupportMessageDto>(
            """
            INSERT INTO support_messages (customer_id, sender_type, sender_name, message_text, is_read_by_agent)
            VALUES (@CustomerId, 'AGENT', @SenderName, @MessageText, TRUE)
            RETURNING id, customer_id, sender_type, sender_name, message_text, created_at AS created_at_utc;
            """,
            new { CustomerId = customerId, SenderName = agentName, MessageText = req.MessageText.Trim() });

        return Ok(saved);
    }
}