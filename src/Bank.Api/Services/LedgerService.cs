using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Bank.Api.Data;
using Bank.Api.Security;
using Bank.Shared.Constants;
using Bank.Shared.Contracts;
using Dapper;
using Npgsql;

namespace Bank.Api.Services;

public sealed record ServiceResult<T>(int StatusCode, T? Data, string? ErrorMessage, string? RawJson = null);

public sealed class LedgerService(
    DbConnectionFactory db,
    PasswordHasher hasher,
    RedisSecurityService redisSecurity,
    AuditService audit)
{
    private sealed record LockedAccountRow(Guid Id, Guid? CustomerId, string AccountNumber, string AccountType, string Status, decimal Balance);
    private sealed record IdempotencyRow(string RequestHash, int ResponseStatus, string ResponseBody);

    public async Task<ServiceResult<TransferReceiptResponse>> ExecuteP2PTransferAsync(
        Guid customerId,
        string idempotencyKey,
        P2PTransferRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 128)
            return new(400, null, $"Valid {DomainConstants.IdempotencyHeaderName} header is required.");

        if (request.Amount <= 0)
            return new(400, null, "Transfer amount must be greater than zero.");

        // 1. Check PIN velocity lockout in Redis
        if (await redisSecurity.IsLockedOutAsync("pin", customerId.ToString()))
            return new(429, null, "Transaction PIN temporarily locked due to repeated failures. Wait 5 minutes.");

        var requestHash = ComputeSha256($"{request.ToAccountNumber.Trim()}|{request.Amount:F2}|{request.Description.Trim()}");

        await using var conn = await db.OpenConnectionAsync(ct);

        // 2. Verify customer's 6-digit PIN hash before touching ledger locks
        var pinHash = await conn.QuerySingleOrDefaultAsync<string>(
            "SELECT pin_hash FROM customers WHERE id = @CustomerId;",
            new { CustomerId = customerId });

        if (pinHash is null || !hasher.Verify(pinHash, request.Pin))
        {
            await redisSecurity.RecordFailureAsync("pin", customerId.ToString());
            await audit.LogAsync(customerId, "RETAIL_CUSTOMER", "PIN_FAILED", "customers", customerId.ToString(), ipAddress);
            return new(401, null, "Invalid 6-digit transaction PIN.");
        }

        await redisSecurity.ClearFailuresAsync("pin", customerId.ToString());

        // 3. Fast idempotency replay check
        var existing = await conn.QuerySingleOrDefaultAsync<IdempotencyRow>(
            """
            SELECT request_hash, response_status, response_body::text AS response_body
            FROM idempotency_records
            WHERE key = @Key AND customer_id = @CustomerId;
            """,
            new { Key = idempotencyKey, CustomerId = customerId });

        if (existing is not null)
        {
            if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
                return new(409, null, "Idempotency-Key was already used with a different transfer payload.");

            return new(existing.ResponseStatus, null, null, existing.ResponseBody);
        }

        // 4. Resolve sender & receiver ledger account IDs
        var senderId = await conn.QuerySingleOrDefaultAsync<Guid?>(
            "SELECT id FROM ledger_accounts WHERE customer_id = @CustomerId AND account_type = 'CUSTOMER';",
            new { CustomerId = customerId });

        var receiverId = await conn.QuerySingleOrDefaultAsync<Guid?>(
            "SELECT id FROM ledger_accounts WHERE account_number = @ToAccount AND account_type = 'CUSTOMER';",
            new { ToAccount = request.ToAccountNumber.Trim() });

        if (senderId is null) return new(404, null, "Sender ledger account not found.");
        if (receiverId is null) return new(404, null, "Recipient account number not found.");
        if (senderId == receiverId) return new(400, null, "Cannot transfer funds to your own account.");

        // 5. Execute atomic ACID transaction with deterministic lock order (ORDER BY id ASC)
        await using var tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var ids = new[] { senderId.Value, receiverId.Value };
            var locked = (await conn.QueryAsync<LockedAccountRow>(
                """
                SELECT id, customer_id, account_number, account_type, status, balance
                FROM ledger_accounts
                WHERE id = ANY(@Ids)
                ORDER BY id ASC
                FOR UPDATE;
                """,
                new { Ids = ids }, tx)).ToDictionary(x => x.Id);

            var sender = locked[senderId.Value];
            var receiver = locked[receiverId.Value];

            if (sender.Status != "ACTIVE")
            {
                await tx.RollbackAsync(ct);
                await audit.LogAsync(customerId, "RETAIL_CUSTOMER", "TRANSFER_FAILED", "ledger_accounts", sender.AccountNumber, ipAddress,
                    new { reason = $"Sender account status is {sender.Status}" });
                return new(422, null, $"Transfer blocked: Your account status is {sender.Status}.");
            }

            if (receiver.Status != "ACTIVE")
            {
                await tx.RollbackAsync(ct);
                await audit.LogAsync(customerId, "RETAIL_CUSTOMER", "TRANSFER_FAILED", "ledger_accounts", receiver.AccountNumber, ipAddress,
                    new { reason = $"Recipient account status is {receiver.Status}" });
                return new(422, null, "Transfer blocked: Recipient account is not active.");
            }

            if (sender.Balance < request.Amount)
            {
                await tx.RollbackAsync(ct);
                await audit.LogAsync(customerId, "RETAIL_CUSTOMER", "TRANSFER_FAILED", "ledger_accounts", sender.AccountNumber, ipAddress,
                    new { reason = "INSUFFICIENT_FUNDS", attempted = request.Amount, available = sender.Balance });
                return new(422, null, "Insufficient available balance.");
            }

            var journalId = Guid.NewGuid();
            var refCode = $"{DomainConstants.BankShortCode}-P2P-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
            var nowUtc = DateTimeOffset.UtcNow;

            await conn.ExecuteAsync(
                """
                INSERT INTO transaction_journals (id, reference_code, tx_type, description, initiated_by_actor_id, actor_type, created_at)
                VALUES (@Id, @RefCode, 'P2P', @Description, @ActorId, 'CUSTOMER', @CreatedAt);
                """,
                new { Id = journalId, RefCode = refCode, Description = request.Description.Trim(), ActorId = customerId, CreatedAt = nowUtc }, tx);

            // Paired double-entry postings: DEBIT sender, CREDIT receiver
            await conn.ExecuteAsync(
                """
                INSERT INTO ledger_postings (journal_id, ledger_account_id, entry_type, amount, created_at)
                VALUES
                    (@JournalId, @SenderId,   'DEBIT',  @Amount, @CreatedAt),
                    (@JournalId, @ReceiverId, 'CREDIT', @Amount, @CreatedAt);
                """,
                new { JournalId = journalId, SenderId = sender.Id, ReceiverId = receiver.Id, Amount = request.Amount, CreatedAt = nowUtc }, tx);

            var senderNewBalance = sender.Balance - request.Amount;

            await conn.ExecuteAsync(
                "UPDATE ledger_accounts SET balance = balance - @Amount, updated_at = NOW() WHERE id = @Id;",
                new { Amount = request.Amount, Id = sender.Id }, tx);

            await conn.ExecuteAsync(
                "UPDATE ledger_accounts SET balance = balance + @Amount, updated_at = NOW() WHERE id = @Id;",
                new { Amount = request.Amount, Id = receiver.Id }, tx);

            var receipt = new TransferReceiptResponse(
                JournalId: journalId,
                ReferenceCode: refCode,
                BankName: DomainConstants.BankBrandName,
                TxType: "P2P",
                FromAccountNumber: sender.AccountNumber,
                ToAccountNumber: receiver.AccountNumber,
                Amount: request.Amount,
                SenderNewBalance: senderNewBalance,
                Description: request.Description.Trim(),
                CreatedAtUtc: nowUtc);

            var receiptJson = JsonSerializer.Serialize(receipt, new JsonSerializerOptions(JsonSerializerDefaults.Web));

            await conn.ExecuteAsync(
                """
                INSERT INTO idempotency_records (key, customer_id, request_hash, response_status, response_body, journal_id)
                VALUES (@Key, @CustomerId, @RequestHash, 200, CAST(@ResponseBody AS jsonb), @JournalId);
                """,
                new { Key = idempotencyKey, CustomerId = customerId, RequestHash = requestHash, ResponseBody = receiptJson, JournalId = journalId }, tx);

            await audit.LogAsync(customerId, "RETAIL_CUSTOMER", "TRANSFER_SUCCESS", "transaction_journals", journalId.ToString(), ipAddress,
                new { refCode, from = sender.AccountNumber, to = receiver.AccountNumber, amount = request.Amount }, conn, tx);

            await tx.CommitAsync(ct);
            return new(200, receipt, null);
        }
        catch (PostgresException pgEx) when (pgEx.SqlState == "23505" && pgEx.ConstraintName == "idempotency_records_pkey")
        {
            // Simultaneous duplicate retry raced on the exact same Idempotency-Key
            await tx.RollbackAsync(ct);
            var winner = await conn.QuerySingleAsync<IdempotencyRow>(
                "SELECT request_hash, response_status, response_body::text AS response_body FROM idempotency_records WHERE key = @Key;",
                new { Key = idempotencyKey });
            return new(winner.ResponseStatus, null, null, winner.ResponseBody);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<ServiceResult<TellerCashReceiptResponse>> ExecuteTellerCashOperationAsync(
        Guid employeeId,
        string employeeRole,
        bool isDeposit,
        TellerCashOperationRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        if (request.Amount <= 0)
            return new(400, null, "Amount must be greater than zero.");

        await using var conn = await db.OpenConnectionAsync(ct);

        var vaultId = await conn.QuerySingleOrDefaultAsync<Guid?>(
            "SELECT id FROM ledger_accounts WHERE account_number = @VaultNo AND account_type = 'SYSTEM_VAULT';",
            new { VaultNo = DomainConstants.CashVaultAccountNumber });

        var customerAccountId = await conn.QuerySingleOrDefaultAsync<Guid?>(
            "SELECT id FROM ledger_accounts WHERE account_number = @AccNo AND account_type = 'CUSTOMER';",
            new { AccNo = request.AccountNumber.Trim() });

        if (vaultId is null) return new(500, null, $"System vault {DomainConstants.CashVaultAccountNumber} is missing.");
        if (customerAccountId is null) return new(404, null, "Customer account not found.");

        await using var tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var ids = new[] { vaultId.Value, customerAccountId.Value };
            var locked = (await conn.QueryAsync<LockedAccountRow>(
                """
                SELECT id, customer_id, account_number, account_type, status, balance
                FROM ledger_accounts
                WHERE id = ANY(@Ids)
                ORDER BY id ASC
                FOR UPDATE;
                """,
                new { Ids = ids }, tx)).ToDictionary(x => x.Id);

            var vault = locked[vaultId.Value];
            var customerAcc = locked[customerAccountId.Value];

            if (customerAcc.Status != "ACTIVE")
            {
                await tx.RollbackAsync(ct);
                return new(422, null, $"Operation rejected: Customer account status is {customerAcc.Status}.");
            }

            if (!isDeposit && customerAcc.Balance < request.Amount)
            {
                await tx.RollbackAsync(ct);
                return new(422, null, "Insufficient customer balance for cash withdrawal.");
            }

            var journalId = Guid.NewGuid();
            var txType = isDeposit ? "CASH_DEPOSIT" : "CASH_WITHDRAWAL";
            var prefix = isDeposit ? "DEP" : "WDR";
            var refCode = $"{DomainConstants.BankShortCode}-{prefix}-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
            var nowUtc = DateTimeOffset.UtcNow;

            await conn.ExecuteAsync(
                """
                INSERT INTO transaction_journals (id, reference_code, tx_type, description, initiated_by_actor_id, actor_type, created_at)
                VALUES (@Id, @RefCode, @TxType, @Description, @ActorId, 'EMPLOYEE', @CreatedAt);
                """,
                new { Id = journalId, RefCode = refCode, TxType = txType, Description = request.Description.Trim(), ActorId = employeeId, CreatedAt = nowUtc }, tx);

            // Deposit: DEBIT Vault (+asset), CREDIT Customer (+liability)
            // Withdrawal: DEBIT Customer (-liability), CREDIT Vault (-asset)
            var debitAccountId = isDeposit ? vault.Id : customerAcc.Id;
            var creditAccountId = isDeposit ? customerAcc.Id : vault.Id;

            await conn.ExecuteAsync(
                """
                INSERT INTO ledger_postings (journal_id, ledger_account_id, entry_type, amount, created_at)
                VALUES
                    (@JournalId, @DebitId,  'DEBIT',  @Amount, @CreatedAt),
                    (@JournalId, @CreditId, 'CREDIT', @Amount, @CreatedAt);
                """,
                new { JournalId = journalId, DebitId = debitAccountId, CreditId = creditAccountId, Amount = request.Amount, CreatedAt = nowUtc }, tx);

            var delta = isDeposit ? request.Amount : -request.Amount;

            await conn.ExecuteAsync(
                "UPDATE ledger_accounts SET balance = balance + @Delta, updated_at = NOW() WHERE id = @Id;",
                new { Delta = delta, Id = vault.Id }, tx);

            await conn.ExecuteAsync(
                "UPDATE ledger_accounts SET balance = balance + @Delta, updated_at = NOW() WHERE id = @Id;",
                new { Delta = delta, Id = customerAcc.Id }, tx);

            await audit.LogAsync(employeeId, employeeRole, txType, "transaction_journals", journalId.ToString(), ipAddress,
                new { refCode, accountNumber = customerAcc.AccountNumber, amount = request.Amount }, conn, tx);

            await tx.CommitAsync(ct);

            return new(200, new TellerCashReceiptResponse(
                JournalId: journalId,
                ReferenceCode: refCode,
                TxType: txType,
                AccountNumber: customerAcc.AccountNumber,
                Amount: request.Amount,
                CustomerNewBalance: customerAcc.Balance + delta,
                VaultBalance: vault.Balance + delta,
                CreatedAtUtc: nowUtc), null);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}