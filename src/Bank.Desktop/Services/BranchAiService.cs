using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Bank.Shared.Contracts;

namespace Bank.Desktop.Services;

public sealed class BranchAiService(BranchApiClient api)
{
    private static readonly HttpClient OllamaHttp = new() { Timeout = TimeSpan.FromSeconds(180) };
    private static readonly Regex AccountNumberRegex = new(@"\b\d{4}-\d{4}\b", RegexOptions.Compiled);

    public async Task<List<string>> GetInstalledModelsAsync(CancellationToken ct = default)
    {
        var models = new List<string>();
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));

            using var res = await OllamaHttp.GetAsync("http://127.0.0.1:11434/api/tags", timeoutCts.Token);
            if (!res.IsSuccessStatusCode) return models;

            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(timeoutCts.Token));
            if (doc.RootElement.TryGetProperty("models", out var arr))
            {
                foreach (var item in arr.EnumerateArray())
                {
                    if (item.TryGetProperty("name", out var nameProp))
                    {
                        var name = nameProp.GetString();
                        if (!string.IsNullOrWhiteSpace(name))
                            models.Add(name);
                    }
                }
            }
        }
        catch
        {
            // Keep default qwen3.5:9b when Ollama is offline
        }

        return models;
    }

    public async Task<string> AskAsync(
        string prompt,
        bool useLocalOllama,
        string ollamaModel,
        string languageCode,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var role = api.ActiveSession?.Role ?? "UNKNOWN";
        var isMy = languageCode == "MY";
        var lowerPrompt = prompt.ToLowerInvariant();

        // 0. Hard privacy guardrail for credential requests
        if (lowerPrompt.Contains("password") || lowerPrompt.Contains("pin") ||
            lowerPrompt.Contains("hash") || lowerPrompt.Contains("secret") ||
            lowerPrompt.Contains("စကားဝှက်"))
        {
            return isMy
                ? "[လုံခြုံရေး ကန့်သတ်ချက်] ဝန်ထမ်းနှင့် Customer များ၏ Password၊ PIN၊ Hash နှင့် ကိုယ်ရေးလုံခြုံရေး အချက်အလက်များကို AI မှ ဝင်ရောက်ကြည့်ရှုခွင့် ပိတ်ထားပါသည်။"
                : "[Security Guardrail] Passwords, 6-digit PINs, Argon2id hashes, National IDs, and authentication secrets are excluded from AI database access by design.";
        }

        // 1. Gather live RBAC-safe branch telemetry
        var overview = (await api.GetBranchOverviewAsync()).Data;
        var accountsDir = (await api.GetAiAccountsDirectoryAsync()).Data ?? [];

        var auditLogs = role is "COMPLIANCE_OFFICER" or "SYSTEM_ADMIN"
            ? (await api.GetAuditLogsAsync(50)).Data
            : null;

        var pendingKyc = role is "COMPLIANCE_OFFICER" or "SYSTEM_ADMIN"
            ? (await api.GetPendingKycAsync()).Data
            : null;

        var recon = role == "SYSTEM_ADMIN"
            ? (await api.RunReconciliationAsync()).Data
            : null;

        ct.ThrowIfCancellationRequested();

        // 2. Detect specific account number(s) or customer name(s) mentioned in the prompt
        var targetQueries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in AccountNumberRegex.Matches(prompt))
            targetQueries.Add(match.Value);

        foreach (var acc in accountsDir)
        {
            var firstName = acc.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if ((!string.IsNullOrWhiteSpace(acc.FullName) && prompt.Contains(acc.FullName, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(firstName) && firstName.Length >= 3 &&
                 Regex.IsMatch(prompt, $@"\b{Regex.Escape(firstName)}\b", RegexOptions.IgnoreCase)))
            {
                targetQueries.Add(acc.AccountNumber);
            }
        }

        var inspectedAccounts = new List<AiCustomerContextDto>();
        foreach (var q in targetQueries.Take(3))
        {
            ct.ThrowIfCancellationRequested();
            var ctxRes = await api.GetAiCustomerContextAsync(q);
            if (ctxRes.IsSuccess && ctxRes.Data is not null)
                inspectedAccounts.Add(ctxRes.Data);
        }

        // 3. Build sanitized telemetry context for Ollama
        var contextBuilder = new StringBuilder();
        contextBuilder.AppendLine($"Signed-In Employee Role: {role}");
        if (overview is not null)
        {
            contextBuilder.AppendLine($"Vault Cash (GL-CASH-VAULT-001): ${overview.VaultCashBalance:N2}");
            contextBuilder.AppendLine($"Total Customer Deposits: ${overview.TotalCustomerDeposits:N2}");
            contextBuilder.AppendLine($"Customers: {overview.TotalCustomers} | Active: {overview.ActiveAccounts} | Frozen: {overview.FrozenAccounts} | Pending KYC: {overview.PendingKycCount}");
            contextBuilder.AppendLine($"Total Ledger Journals: {overview.TotalJournalCount}");
        }

        if (accountsDir.Count > 0)
        {
            contextBuilder.AppendLine("\nSANITIZED CUSTOMER ACCOUNTS DIRECTORY (No passwords/PINs/NRC):");
            foreach (var a in accountsDir)
                contextBuilder.AppendLine($"- {a.AccountNumber} | {a.FullName} | Status={a.AccountStatus} | KYC={a.KycStatus} | Balance=${a.Balance:N2}");
        }

        if (inspectedAccounts.Count > 0)
        {
            contextBuilder.AppendLine("\nDETAILED ACCOUNT INSPECTION:");
            foreach (var acc in inspectedAccounts)
            {
                contextBuilder.AppendLine($"Account {acc.AccountNumber} ({acc.FullName}): Status={acc.AccountStatus}, KYC={acc.KycStatus}, Balance=${acc.Balance:N2}, Created={acc.CreatedAtUtc:yyyy-MM-dd}");

                if (acc.RecentTransactions.Count == 0)
                    contextBuilder.AppendLine("  Recent Transactions: None");
                else
                {
                    contextBuilder.AppendLine($"  Recent Transactions ({acc.RecentTransactions.Count}):");
                    foreach (var tx in acc.RecentTransactions)
                        contextBuilder.AppendLine($"    * {tx.CreatedAtUtc:yyyy-MM-dd HH:mm} | {tx.ReferenceCode} | {tx.TxType} | {tx.EntryType} ${tx.Amount:N2} | {tx.Description}");
                }

                if (acc.RecentAuditEvents.Count > 0)
                {
                    contextBuilder.AppendLine($"  Recent Security Audit Events ({acc.RecentAuditEvents.Count}):");
                    foreach (var ev in acc.RecentAuditEvents)
                        contextBuilder.AppendLine($"    * {ev.CreatedAtUtc:yyyy-MM-dd HH:mm} | {ev.Action} by {ev.ActorRole}");
                }
            }
        }

        if (recon is not null)
            contextBuilder.AppendLine($"\nGlobal Reconciliation: Balanced={recon.IsBalanced}, TotalDebits=${recon.TotalDebits:N2}, TotalCredits=${recon.TotalCredits:N2}, NetDiff=${recon.NetDifference:N2}");

        if (auditLogs is not null)
        {
            var failedLogins = auditLogs.Count(x => x.Action.Contains("FAILED"));
            var freezes = auditLogs.Count(x => x.Action == "ACCOUNT_FREEZE");
            contextBuilder.AppendLine($"Recent 50 Branch Audit Events: {auditLogs.Count} total, {failedLogins} failed attempts, {freezes} freeze events.");
        }

        if (pendingKyc is not null)
            contextBuilder.AppendLine($"Pending KYC Queue ({pendingKyc.Count}): {(pendingKyc.Count == 0 ? "None" : string.Join(", ", pendingKyc.Select(k => $"{k.FullName} ({k.AccountNumber})")))}");

        // 4. Local Ollama Mode
        if (useLocalOllama)
        {
            var selectedModel = string.IsNullOrWhiteSpace(ollamaModel) ? "qwen3.5:9b" : ollamaModel.Trim();
            try
            {
                var langInstruction = isMy
                    ? "Reply clearly in natural Myanmar (Burmese) language."
                    : "Reply clearly and concisely in English.";

                var fullPrompt =
                    "You are the Fortune Bank internal branch AI copilot. " +
                    "Use ONLY the sanitized live database telemetry below. Never invent balances, transactions, or personal details. " +
                    "If asked for passwords, PINs, or private IDs, state that they are protected and unavailable.\n" +
                    $"{langInstruction}\n\n" +
                    $"LIVE SANITIZED DATABASE TELEMETRY:\n{contextBuilder}\nUSER QUESTION:\n{prompt}";

                using var res = await OllamaHttp.PostAsJsonAsync(
                    "http://127.0.0.1:11434/api/generate",
                    new { model = selectedModel, prompt = fullPrompt, stream = false },
                    ct);

                var rawBody = await res.Content.ReadAsStringAsync(ct);

                if (!res.IsSuccessStatusCode)
                    return $"[Ollama Error • HTTP {(int)res.StatusCode}]\nModel: {selectedModel}\n{rawBody}";

                using var doc = JsonDocument.Parse(rawBody);
                if (doc.RootElement.TryGetProperty("response", out var respProp))
                {
                    var text = respProp.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(text))
                        return $"[Local Ollama • {selectedModel}]\n{text}";
                }

                return $"[Local Ollama • {selectedModel}]\n(Empty response returned by model.)";
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return $"[Ollama Connection Error]\n{ex.Message}\n\nMake sure Ollama is running on port 11434 (or uncheck Local Ollama to use the offline analyzer).";
            }
        }

        // 5. Built-In Offline Analyzer (Supports Specific Account Inspection too!)
        if (inspectedAccounts.Count > 0)
        {
            var sb = new StringBuilder();
            foreach (var acc in inspectedAccounts)
            {
                var failedCount = acc.RecentAuditEvents.Count(e => e.Action.Contains("FAILED"));
                var riskLevel = acc.AccountStatus == "FROZEN" ? "HIGH (FROZEN)"
                    : failedCount >= 2 ? "ELEVATED (Repeated Failures)"
                    : acc.KycStatus != "APPROVED" ? "PENDING VERIFICATION"
                    : "LOW (Normal)";

                if (isMy)
                {
                    sb.AppendLine($"[အကောင့် စစ်ဆေးချက် • {acc.AccountNumber}]");
                    sb.AppendLine($"• အမည်: {acc.FullName} | အခြေအနေ: {acc.AccountStatus} | KYC: {acc.KycStatus}");
                    sb.AppendLine($"• လက်ကျန်ငွေ: ${acc.Balance:N2} | အန္တရာယ်အဆင့်: {riskLevel}");
                    sb.AppendLine($"• မကြာသေးမီ ငွေလွှဲ/သွင်းထုတ်: {acc.RecentTransactions.Count} ကြိမ် | Security မှတ်တမ်း: {acc.RecentAuditEvents.Count} ခု");
                }
                else
                {
                    sb.AppendLine($"[Account Inspection • {acc.AccountNumber}]");
                    sb.AppendLine($"• Holder: {acc.FullName} | Status: {acc.AccountStatus} | KYC: {acc.KycStatus}");
                    sb.AppendLine($"• Balance: ${acc.Balance:N2} | Risk Level: {riskLevel}");
                    sb.AppendLine($"• Recent Transactions: {acc.RecentTransactions.Count} | Security Audit Events: {acc.RecentAuditEvents.Count}");
                    foreach (var tx in acc.RecentTransactions.Take(3))
                        sb.AppendLine($"  - {tx.ReferenceCode}: {tx.TxType} ({tx.EntryType} ${tx.Amount:N2})");
                }
                sb.AppendLine();
            }
            return sb.ToString().Trim();
        }

        if (targetQueries.Count > 0 && inspectedAccounts.Count == 0)
        {
            return isMy
                ? $"အကောင့် {string.Join(", ", targetQueries)} ကို ဒေတာဘေ့စ်တွင် မတွေ့ရှိပါ။"
                : $"No customer account matched {string.Join(", ", targetQueries)}.";
        }

        if (lowerPrompt.Contains("risk") || lowerPrompt.Contains("audit") || lowerPrompt.Contains("fail") || lowerPrompt.Contains("အန္တရာယ်"))
        {
            if (auditLogs is null)
                return isMy
                    ? "သင့်ရာထူးသည် Audit Log ကြည့်ရှုခွင့် မရှိပါ။"
                    : "Your current role does not have Audit Log access. Sign in as Compliance Officer or System Admin.";

            var failed = auditLogs.Count(x => x.Action.Contains("FAILED"));
            var freezes = auditLogs.Count(x => x.Action == "ACCOUNT_FREEZE");
            return isMy
                ? $"[Smart Risk Scan]\n• Audit မှတ်တမ်း: {auditLogs.Count} ခု | မအောင်မြင်မှု: {failed} ကြိမ် | Freeze: {freezes} ကြိမ်"
                : $"[Smart Risk Scan]\n• Scanned {auditLogs.Count} audit events | Failed attempts: {failed} | Freeze actions: {freezes}";
        }

        if (lowerPrompt.Contains("kyc") || lowerPrompt.Contains("pending"))
        {
            var count = overview?.PendingKycCount ?? 0;
            var names = pendingKyc is { Count: > 0 }
                ? string.Join(", ", pendingKyc.Select(k => $"{k.FullName} ({k.AccountNumber})"))
                : "None";
            return isMy
                ? $"[KYC စိစစ်ချက်]\n• စောင့်ဆိုင်းနေသော KYC: {count} ခု ({names})"
                : $"[KYC Queue]\n• Pending verifications: {count} ({names})";
        }

        return isMy
            ? $"[Fortune Bank AI အကျဉ်းချုပ်]\n• Vault: ${overview?.VaultCashBalance ?? 0:N2} | Customer အပ်ငွေ: ${overview?.TotalCustomerDeposits ?? 0:N2}\n• Active: {overview?.ActiveAccounts ?? 0} | Frozen: {overview?.FrozenAccounts ?? 0} | Pending KYC: {overview?.PendingKycCount ?? 0}\n• အကောင့်နံပါတ် (ဥပမာ 1000-0001) ထည့်မေးပြီး စစ်ဆေးနိုင်ပါသည်။"
            : $"[Fortune Bank Smart Summary]\n• Vault Cash: ${overview?.VaultCashBalance ?? 0:N2} | Customer Deposits: ${overview?.TotalCustomerDeposits ?? 0:N2}\n• Active: {overview?.ActiveAccounts ?? 0} | Frozen: {overview?.FrozenAccounts ?? 0} | Pending KYC: {overview?.PendingKycCount ?? 0}\n• Mention any account number (e.g., \"Check 1000-0001 risk status\") to inspect it directly.";
    }
}