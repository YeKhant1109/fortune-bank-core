using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace Bank.ConcurrencyTests;

public sealed class DoubleSpendConcurrencyTests(ITestOutputHelper output)
{
    private static readonly string BaseUrl =
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BANK_API_URL"))
        ? "https://fortune-bank-api.onrender.com"
        : Environment.GetEnvironmentVariable("BANK_API_URL")!.Trim().TrimEnd('/');

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private sealed record AuthTokenRes(string AccessToken);
    private sealed record DashboardRes(string AccountNumber, string AccountStatus, decimal Balance);
    private sealed record ReconciliationRes(decimal TotalDebits, decimal TotalCredits, decimal NetDiff, bool? IsBalanced, bool? Balanced, string? Status);

    [Fact]
    public async Task TenConcurrentTransfers_ShouldPreventDoubleSpend_AndKeepLedgerBalanced()
    {
        using var http = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl),
            Timeout = TimeSpan.FromSeconds(90)
        };

        // 1. Login as System Admin (for end-of-test double-entry reconciliation)
        var adminToken = await LoginStaffAsync(http, "admin01", "Password123!");
        Assert.False(string.IsNullOrWhiteSpace(adminToken), "Admin login failed.");

        // 2. Login as an ACTIVE retail customer with balance >= $20
        var senderEmail = Environment.GetEnvironmentVariable("TEST_SENDER_EMAIL") ?? "alice@fortunebank.test";
        var senderPassword = Environment.GetEnvironmentVariable("TEST_SENDER_PASSWORD") ?? "Password123!";
        var senderPin = Environment.GetEnvironmentVariable("TEST_SENDER_PIN") ?? "123456";
        var recipientAccount = Environment.GetEnvironmentVariable("TEST_RECIPIENT_ACC") ?? "1000-0002";

        var customerToken = await LoginCustomerAsync(http, senderEmail, senderPassword);
        var beforeDash = await GetDashboardAsync(http, customerToken);

        output.WriteLine($"Target API: {BaseUrl}");
        output.WriteLine($"Sender {beforeDash.AccountNumber} starting balance: ${beforeDash.Balance:F2}");
        Assert.Equal("ACTIVE", beforeDash.AccountStatus);
        Assert.True(beforeDash.Balance >= 5m, "Sender needs at least $20.00 balance. Deposit cash via Bank.Desktop first.");

        // Send 40% of balance per thread so at most 2 of 10 simultaneous calls can succeed
        var perTransferAmount = Math.Round(beforeDash.Balance * 0.40m, 2, MidpointRounding.AwayFromZero);
        var maxAllowedSuccesses = (int)Math.Floor(beforeDash.Balance / perTransferAmount);

        output.WriteLine($"Firing 10 simultaneous transfers of ${perTransferAmount:F2} to {recipientAccount} (max allowed successes: {maxAllowedSuccesses})...");

        // 3. Release all 10 HTTP transfer requests simultaneously
        using var gate = new ManualResetEventSlim(false);
        var tasks = Enumerable.Range(1, 10).Select(i => Task.Run(async () =>
        {
            gate.Wait();

            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/retail/transfers");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customerToken);
            req.Headers.Add("Idempotency-Key", $"conc-test-{Guid.NewGuid():N}");
            req.Content = JsonContent.Create(new
            {
                toAccountNumber = recipientAccount,
                amount = perTransferAmount,
                description = $"Concurrency stress test #{i}",
                pin = senderPin
            });

            using var res = await http.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();
            return (Index: i, Status: res.StatusCode, Body: body);
        })).ToArray();

        gate.Set();
        var results = await Task.WhenAll(tasks);

        foreach (var r in results.OrderBy(x => x.Index))
        {
            var snippet = r.Body.Length > 120 ? r.Body[..120] + "..." : r.Body;
            output.WriteLine($"Thread #{r.Index:00}: HTTP {(int)r.Status} {r.Status} | {snippet}");
        }

        var succeeded = results.Count(r => r.Status == HttpStatusCode.OK || r.Status == HttpStatusCode.Created);
        var serverErrors = results.Count(r => (int)r.Status >= 500);

        // 4. Verify ending balance is never negative and matches exact successful transfers
        var afterDash = await GetDashboardAsync(http, customerToken);
        var expectedBalance = beforeDash.Balance - (succeeded * perTransferAmount);

        output.WriteLine($"Succeeded: {succeeded} / 10 | Server 5xx: {serverErrors}");
        output.WriteLine($"Ending balance: ${afterDash.Balance:F2} (Expected: ${expectedBalance:F2})");

        Assert.Equal(0, serverErrors);
        Assert.InRange(succeeded, 1, maxAllowedSuccesses);
        Assert.True(afterDash.Balance >= 0m, "CRITICAL: Balance went negative (double-spend occurred)!");
        Assert.Equal(expectedBalance, afterDash.Balance);

        // 5. Verify bank-wide double-entry ledger reconciliation
        var recon = await RunReconciliationAsync(http, adminToken);
        var diff = recon.TotalDebits - recon.TotalCredits;
        var isBalanced = recon.IsBalanced ?? recon.Balanced ?? (diff == 0.00m);
        output.WriteLine($"Reconciliation -> Debits: {recon.TotalDebits:F2}, Credits: {recon.TotalCredits:F2}, NetDiff: {diff:F2}, Balanced: {isBalanced}");
        Assert.True(recon.TotalDebits > 0m, "Expected non-zero posted ledger volume.");
        Assert.Equal(recon.TotalDebits, recon.TotalCredits);
        Assert.Equal(0.00m, diff);
    }

    private static async Task<string> LoginStaffAsync(HttpClient http, string username, string password)
    {
        var res = await http.PostAsJsonAsync("/api/v1/branch/auth/login", new { username, password });
        var body = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, $"Staff login failed ({(int)res.StatusCode}): {body}");
        return JsonSerializer.Deserialize<AuthTokenRes>(body, JsonOpts)!.AccessToken;
    }

    private static async Task<string> LoginCustomerAsync(HttpClient http, string email, string password)
    {
        var res = await http.PostAsJsonAsync("/api/v1/retail/auth/login", new { emailOrPhone = email, password });
        var body = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, $"Customer login failed ({(int)res.StatusCode}): {body}");
        return JsonSerializer.Deserialize<AuthTokenRes>(body, JsonOpts)!.AccessToken;
    }

    private static async Task<DashboardRes> GetDashboardAsync(HttpClient http, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/retail/dashboard");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var res = await http.SendAsync(req);
        var body = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, $"Dashboard failed ({(int)res.StatusCode}): {body}");
        return JsonSerializer.Deserialize<DashboardRes>(body, JsonOpts)!;
    }

    private static async Task<ReconciliationRes> RunReconciliationAsync(HttpClient http, string adminToken)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/reconciliation");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        using var res = await http.SendAsync(req);
        var body = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, $"Reconciliation failed ({(int)res.StatusCode}): {body}");
        return JsonSerializer.Deserialize<ReconciliationRes>(body, JsonOpts)!;
    }
}

