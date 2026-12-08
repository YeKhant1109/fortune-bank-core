using Bank.Api.Data;
using Bank.Api.Services;
using Bank.Api.Security;
using Bank.Shared.Constants;
using Bank.Shared.Contracts;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bank.Api.Controllers;

[ApiController]
[Authorize(Policy = DomainConstants.Policies.RetailCustomer)]
[Route(DomainConstants.Routes.RetailPrefix)]
public sealed class RetailBankingController(
    DbConnectionFactory db,
    LedgerService ledger,
    AuditService audit,
    PasswordHasher hasher,
    CustomerTierAndDuplicateService tierService) : ControllerBase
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

    [HttpGet("tier")]
    public async Task<ActionResult<AccountTierInfo>> GetAccountTier(CancellationToken ct)
    {
        var tier = await tierService.GetCustomerTierAsync(CurrentCustomerId, ct);
        return Ok(tier);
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
        var limitError = await tierService.CheckTransferLimitAsync(CurrentCustomerId, req.Amount, ct);
        if (limitError is not null)
            return UnprocessableEntity(new { error = limitError });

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

    [HttpGet("profile")]
    public async Task<ActionResult<CustomerProfileDto>> GetProfile(CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

        var profile = await conn.QuerySingleOrDefaultAsync<CustomerProfileDto>(
            """
            SELECT c.id AS customer_id,
                   a.account_number,
                   c.full_name,
                   c.email,
                   c.phone,
                   c.address,
                   COALESCE((SELECT national_id_number FROM kyc_verifications WHERE customer_id = c.id LIMIT 1), 'N/A') AS national_id_number,
                   a.status AS account_status,
                   c.kyc_status,
                   c.daily_transfer_limit,
                   c.profile_photo_base64,
                   EXISTS(SELECT 1 FROM profile_change_requests WHERE customer_id = c.id AND status = 'PENDING') AS has_pending_profile_change
            FROM customers c
            JOIN ledger_accounts a ON a.customer_id = c.id AND a.account_type = 'CUSTOMER'
            WHERE c.id = @CustomerId;
            """,
            new { CustomerId = CurrentCustomerId });

        return profile is null ? NotFound(new { error = "Profile not found." }) : Ok(profile);
    }

    [HttpPost("profile/change-request")]
    public async Task<IActionResult> SubmitProfileChange(
        [FromBody] SubmitProfileChangeRequest req,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.FullName) || string.IsNullOrWhiteSpace(req.Phone))
            return BadRequest(new { error = "Full name and phone number are required." });

        // Validate Myanmar NRC format and block duplicate Phone or NRC belonging to another customer
        var dupError = await tierService.ValidateIdentityUniquenessAsync(
            email: null,
            phone: req.Phone,
            nrcNumber: req.NationalIdNumber,
            excludeCustomerId: CurrentCustomerId,
            ct: ct);

        if (dupError is not null)
            return Conflict(new { error = dupError });

        // Guard against oversized payloads (~1.5 MB base64 max per image)
        if ((req.NewPhotoBase64?.Length ?? 0) > 2_000_000 || (req.NrcPhotoBase64?.Length ?? 0) > 2_000_000)
            return BadRequest(new { error = "Uploaded photo is too large. Please pick a smaller image." });

        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var existingPending = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM profile_change_requests WHERE customer_id = @CustomerId AND status = 'PENDING';",
            new { CustomerId = CurrentCustomerId }, tx);

        if (existingPending > 0)
        {
            await tx.RollbackAsync(ct);
            return Conflict(new { error = "You already have a profile update waiting for Fortune Bank branch verification." });
        }

        var accountNumber = await conn.ExecuteScalarAsync<string>(
            "SELECT account_number FROM ledger_accounts WHERE customer_id = @CustomerId AND account_type = 'CUSTOMER';",
            new { CustomerId = CurrentCustomerId }, tx);

        var requestId = await conn.ExecuteScalarAsync<Guid>(
            """
            INSERT INTO profile_change_requests
                (customer_id, account_number, requested_full_name, requested_phone,
                 requested_address, requested_national_id, new_photo_base64, nrc_photo_base64, reason)
            VALUES
                (@CustomerId, @AccountNumber, @FullName, @Phone,
                 @Address, @NationalId, @NewPhoto, @NrcPhoto, @Reason)
            RETURNING id;
            """,
            new
            {
                CustomerId = CurrentCustomerId,
                AccountNumber = accountNumber,
                FullName = req.FullName.Trim(),
                Phone = req.Phone.Trim(),
                Address = string.IsNullOrWhiteSpace(req.Address) ? "Yangon, Myanmar" : req.Address.Trim(),
                NationalId = string.IsNullOrWhiteSpace(req.NationalIdNumber)
                    ? string.Empty
                    : CustomerTierAndDuplicateService.NormalizeMyanmarNrc(req.NationalIdNumber),
                NewPhoto = req.NewPhotoBase64,
                NrcPhoto = req.NrcPhotoBase64,
                Reason = string.IsNullOrWhiteSpace(req.Reason) ? "Customer profile & photo update" : req.Reason.Trim()
            }, tx);

        // Real bank security rule: require branch re-verification before outgoing transfers resume
        await conn.ExecuteAsync(
            "UPDATE customers SET kyc_status = 'PENDING' WHERE id = @CustomerId;",
            new { CustomerId = CurrentCustomerId }, tx);

        await conn.ExecuteAsync(
            "UPDATE ledger_accounts SET status = 'PENDING_KYC' WHERE customer_id = @CustomerId AND status = 'ACTIVE';",
            new { CustomerId = CurrentCustomerId }, tx);

        await audit.LogAsync(
            CurrentCustomerId,
            "RETAIL_CUSTOMER",
            "PROFILE_REVERIFICATION_REQUESTED",
            "profile_change_requests",
            requestId.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            new { accountNumber, hasNewPhoto = !string.IsNullOrWhiteSpace(req.NewPhotoBase64) },
            conn,
            tx);

        await tx.CommitAsync(ct);

        return Ok(new
        {
            requestId,
            status = "PENDING",
            message = "Profile update submitted. Your account requires Fortune Bank branch re-verification before outgoing transfers resume."
        });
    }

    [HttpPost("profile/pin")]
    public async Task<IActionResult> ChangeTransactionPin([FromBody] ChangePinRequest req, CancellationToken ct)
    {
        if (req.NewPin.Length != 6 || !req.NewPin.All(char.IsDigit))
            return BadRequest(new { error = "New transaction PIN must be exactly 6 digits." });

        await using var conn = await db.OpenConnectionAsync(ct);
        var currentPinHash = await conn.ExecuteScalarAsync<string?>(
            "SELECT pin_hash FROM customers WHERE id = @CustomerId;",
            new { CustomerId = CurrentCustomerId });

        if (currentPinHash is null || !hasher.Verify(currentPinHash, req.CurrentPin))
            return Unauthorized(new { error = "Current 6-digit PIN is incorrect." });

        var newHash = hasher.Hash(req.NewPin);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await conn.ExecuteAsync(
            "UPDATE customers SET pin_hash = @PinHash WHERE id = @CustomerId;",
            new { PinHash = newHash, CustomerId = CurrentCustomerId }, tx);

        await audit.LogAsync(
            CurrentCustomerId, "RETAIL_CUSTOMER", "PIN_CHANGED", "customers",
            CurrentCustomerId.ToString(), HttpContext.Connection.RemoteIpAddress?.ToString(),
            new { updated = true }, conn, tx);

        await tx.CommitAsync(ct);
        return Ok(new { message = "6-digit transaction PIN updated successfully." });
    }

    [HttpGet("support/messages")]
    public async Task<ActionResult<IReadOnlyList<SupportMessageDto>>> GetSupportMessages(CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);

        await conn.ExecuteAsync(
            "UPDATE support_messages SET is_read_by_customer = TRUE WHERE customer_id = @CustomerId AND sender_type = 'AGENT' AND is_read_by_customer = FALSE;",
            new { CustomerId = CurrentCustomerId });

        var messages = (await conn.QueryAsync<SupportMessageDto>(
            """
            SELECT id, customer_id, sender_type, sender_name, message_text, created_at AS created_at_utc
            FROM support_messages
            WHERE customer_id = @CustomerId
            ORDER BY created_at ASC
            LIMIT 200;
            """,
            new { CustomerId = CurrentCustomerId })).ToList();

        return Ok(messages);
    }

    [HttpPost("support/messages")]
    public async Task<ActionResult<SupportMessageDto>> SendSupportMessage(
        [FromBody] SendSupportMessageRequest req,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.MessageText))
            return BadRequest(new { error = "Message cannot be empty." });

        await using var conn = await db.OpenConnectionAsync(ct);
        var customerName = await conn.ExecuteScalarAsync<string>(
            "SELECT full_name FROM customers WHERE id = @CustomerId;",
            new { CustomerId = CurrentCustomerId }) ?? "Customer";

        var saved = await conn.QuerySingleAsync<SupportMessageDto>(
            """
            INSERT INTO support_messages (customer_id, sender_type, sender_name, message_text, is_read_by_customer)
            VALUES (@CustomerId, 'CUSTOMER', @SenderName, @MessageText, TRUE)
            RETURNING id, customer_id, sender_type, sender_name, message_text, created_at AS created_at_utc;
            """,
            new { CustomerId = CurrentCustomerId, SenderName = customerName, MessageText = req.MessageText.Trim() });

        return Ok(saved);
    }

    [HttpPost("bill-pay")]
    public async Task<ActionResult<TransferReceiptResponse>> PayMyanmarBill(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] BillPaymentRequest req,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest(new { error = "Missing Idempotency-Key header." });

        if (req.Amount <= 0)
            return BadRequest(new { error = "Amount must be greater than zero." });

        var allowedBillers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MPT", "ATOM", "OOREDOO", "MYTEL", "YESC_POWER", "FIBER_NET",
            "STEAM_GC", "MLBB_DIA", "APPLE_GC", "GPLAY_GC", "PSN_GC", "ROBLOX_GC",
            "CHARITY_MM"
        };

        if (!allowedBillers.Contains(req.BillerCode))
            return BadRequest(new { error = "Unsupported Myanmar biller code." });

        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        // 1. Check Idempotency replay
        var cached = await conn.QuerySingleOrDefaultAsync<(Guid CustomerId, string ResponseBody)>(
            """
            SELECT customer_id, response_body::text
            FROM idempotency_records
            WHERE key = @Key;
            """,
            new { Key = idempotencyKey }, tx);

        if (cached != default)
        {
            await tx.RollbackAsync(ct);
            if (cached.CustomerId != CurrentCustomerId)
                return Conflict(new { error = "Idempotency key has already been used." });
            return Content(cached.ResponseBody, "application/json");
        }

        // 2. Verify PIN & Level 1 / Level 2 limits
        var customer = await conn.QuerySingleAsync<(string PinHash, decimal DailyLimit)>(
            "SELECT pin_hash, daily_transfer_limit FROM customers WHERE id = @CustomerId;",
            new { CustomerId = CurrentCustomerId }, tx);

        if (!hasher.Verify(customer.PinHash, req.Pin))
        {
            await tx.RollbackAsync(ct);
            return Unauthorized(new { error = "Invalid 6-digit transaction PIN." });
        }

        var limitError = await tierService.CheckTransferLimitAsync(CurrentCustomerId, req.Amount, ct);
        if (limitError is not null)
        {
            await tx.RollbackAsync(ct);
            return UnprocessableEntity(new { error = limitError });
        }

        // 3. Lock customer account & biller pool in deterministic ID order (deadlock-free)
        var sender = await conn.QuerySingleAsync<(Guid Id, string AccountNumber, string Status, decimal Balance)>(
            """
            SELECT id, account_number, status, balance
            FROM ledger_accounts
            WHERE customer_id = @CustomerId AND account_type = 'CUSTOMER'
            FOR UPDATE;
            """,
            new { CustomerId = CurrentCustomerId }, tx);

        if (sender.Status != "ACTIVE")
        {
            await tx.RollbackAsync(ct);
            return StatusCode(403, new { error = $"Account status is {sender.Status}. Branch verification required." });
        }

        if (sender.Balance < req.Amount)
        {
            await tx.RollbackAsync(ct);
            return BadRequest(new { error = "Insufficient balance for this payment." });
        }

        var billerPool = await conn.QuerySingleAsync<(Guid Id, string AccountNumber)>(
            """
            SELECT id, account_number
            FROM ledger_accounts
            WHERE account_number = @BillerNo
            FOR UPDATE;
            """,
            new { BillerNo = DomainConstants.BillerPoolAccountNumber }, tx);

        var txType = req.Category.Equals("MOBILE_TOPUP", StringComparison.OrdinalIgnoreCase)
            ? "MOBILE_TOPUP"
            : "BILL_PAYMENT";

        var refCode = $"FTB-MM-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}";
        var description = $"{req.BillerCode.ToUpperInvariant()} ({req.ReferenceTarget.Trim()})";

        // 4. Double-entry Journal + Postings (Debit Customer, Credit GL-BILLER-POOL-001)
        var journalId = Guid.NewGuid();
        var nowUtc = DateTime.UtcNow;

        await conn.ExecuteAsync(
            """
            INSERT INTO transaction_journals (id, reference_code, tx_type, description, initiated_by_actor_id, actor_type, created_at)
            VALUES (@Id, @RefCode, @TxType, @Description, @CustomerId, 'CUSTOMER', @CreatedAt);
            """,
            new { Id = journalId, RefCode = refCode, TxType = txType, Description = description, CustomerId = CurrentCustomerId, CreatedAt = nowUtc }, tx);

        await conn.ExecuteAsync(
            """
            INSERT INTO ledger_postings (journal_id, ledger_account_id, entry_type, amount) VALUES
                (@JournalId, @SenderId, 'DEBIT', @Amount),
                (@JournalId, @BillerId, 'CREDIT', @Amount);
            """,
            new { JournalId = journalId, SenderId = sender.Id, BillerId = billerPool.Id, req.Amount }, tx);

        var newBalance = await conn.ExecuteScalarAsync<decimal>(
            "UPDATE ledger_accounts SET balance = balance - @Amount WHERE id = @Id RETURNING balance;",
            new { req.Amount, Id = sender.Id }, tx);

        await conn.ExecuteAsync(
            "UPDATE ledger_accounts SET balance = balance + @Amount WHERE id = @Id;",
            new { req.Amount, Id = billerPool.Id }, tx);

        var receipt = new TransferReceiptResponse(
            journalId,
            refCode,
            DomainConstants.BankBrandName,
            txType,
            sender.AccountNumber,
            $"{req.BillerCode.ToUpperInvariant()} • {req.ReferenceTarget.Trim()}",
            req.Amount,
            newBalance,
            description,
            nowUtc);

        var receiptJson = System.Text.Json.JsonSerializer.Serialize(
            receipt, new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase });

        await conn.ExecuteAsync(
            """
            INSERT INTO idempotency_records (key, customer_id, request_hash, response_status, response_body, journal_id)
            VALUES (@Key, @CustomerId, @RequestHash, 200, CAST(@Body AS jsonb), @JournalId);
            """,
            new
            {
                Key = idempotencyKey,
                CustomerId = CurrentCustomerId,
                RequestHash = "/api/v1/retail/bill-pay",
                Body = receiptJson,
                JournalId = journalId
            }, tx);

        await audit.LogAsync(
            CurrentCustomerId, "RETAIL_CUSTOMER", txType, "transaction_journals",
            journalId.ToString(), HttpContext.Connection.RemoteIpAddress?.ToString(),
            new { req.BillerCode, req.ReferenceTarget, req.Amount, refCode }, conn, tx);

        await tx.CommitAsync(ct);
        return Ok(receipt);
    }
}