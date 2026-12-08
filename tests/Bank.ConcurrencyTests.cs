using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace Bank.ConcurrencyTests;

public sealed class DoubleSpendConcurrencyTests(ITestOutputHelper output)
{
    // Point to your live Render API (or override with BANK_API_URL=http://localhost:5273 for local speed)
    private static readonly string BaseUrl =
        Environment.GetEnvironmentVariable("BANK_API_URL")?.TrimEnd('/')
        ?? "https://fortune-bank-api.onrender.com";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private sealed record AuthTokenRes(string AccessToken);
    private sealed record DashboardRes(string AccountNumber, string AccountStatus, decimal Balance);
    private sealed record ReconciliationRes(decimal TotalDebits, decimal TotalCredits, decimal NetDiff, bool IsBalanced);

    [Fact]
    public async Task TenConcurrentTransfers_ShouldPreventDoubleSpend_AndKeepLedgerBalanced()
    {
        using var http = new HttpClient
        {
            BaseAddress = new Uri(BaseUrl),
            Timeout = TimeSpan.FromSeconds(60)
        };

        // 1. Login as Branch Admin to inspect/fund test sender cleanly
        var adminToken = await LoginStaffAsync(http, "admin01", "Password123!");
        Assert.False(string.IsNullOrWhiteSpace(adminToken), "Admin login failed.");

        // 2. Login as seeded retail sender (alice) and check balance
        //    Update email/password/pin/recipient below if your seed uses different test accounts.
        var senderEmail = Environment.GetEnvironmentVariable("TEST_SENDER_EMAIL") ?? "alice@fortunebank.test";
        var senderPassword = Environment.GetEnvironmentVariable("TEST_SENDER_PASSWORD") ?? "Password123!";
        var senderPin = Environment.GetEnvironmentVariable("TEST_SENDER_PIN") ?? "123456";
        var recipientAccount = Environment.GetEnvironmentVariable("TEST_RECIPIENT_ACC") ?? "1000-0002";

        var customerToken = await LoginCustomerAsync(http, senderEmail, senderPassword);
        var beforeDash = await GetDashboardAsync(http, customerToken);

        output.WriteLine($"Sender {beforeDash.AccountNumber} starting balance: ${beforeDash.Balance:F2}");
        Assert.Equal("ACTIVE", beforeDash.AccountStatus);
        Assert.True(beforeDash.Balance >= 20m, "Sender needs at least $20.00 balance to run concurrency test.");

        // Choose a transfer amount equal to 40% of balance so at most 2 of 10 simultaneous calls can succeed
        var perTransferAmount = Math.Round(beforeDash.Balance * 0.40m, 2, MidpointRounding.AwayFromZero);
        var maxAllowedSuccesses = (int)Math.Floor(beforeDash.Balance / perTransferAmount);

        output.WriteLine($"Firing 10 simultaneous transfers of ${perTransferAmount:F2} each (max possible successes: {maxAllowedSuccesses})...");

        // 3. Fire 10 simultaneous HTTP requests using a barrier so they hit Bank.Api at the exact same instant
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

        gate.Set(); // Release all 10 threads together
        var results = await Task.WhenAll(tasks);

        foreach (var r in results.OrderBy(x => x.Index))
            output.WriteLine($"Thread #{r.Index:00}: HTTP {(int)r.Status} {r.Status}");

        var succeeded = results.Count(r => r.Status == HttpStatusCode.OK || r.Status == HttpStatusCode.Created);
        var rejected = results.Count(r => r.Status == HttpStatusCode.BadRequest
                                       || r.Status == HttpStatusCode.UnprocessableEntity
                                       || r.Status == HttpStatusCode.Conflict);

        // 4. Verify post-attack balance is never negative and matches exact math
        var afterDash = await GetDashboardAsync(http, customerToken);
        var expectedBalance = beforeDash.Balance - (succeeded * perTransferAmount);

        output.WriteLine($"Succeeded: {succeeded}, Rejected: {rejected}, Ending balance: ${afterDash.Balance:F2} (Expected: ${expectedBalance:F2})");

        Assert.InRange(succeeded, 1, maxAllowedSuccesses);
        Assert.Equal(10 - succeeded, rejected);
        Assert.True(afterDash.Balance >= 0m, "CRITICAL: Balance went negative (double-spend occurred)!");
        Assert.Equal(expectedBalance, afterDash.Balance);

        // 5. Run double-entry bank-wide reconciliation as System Admin
        var recon = await RunReconciliationAsync(http, adminToken);
        output.WriteLine($"Reconciliation -> Debits: {recon.TotalDebits:F2}, Credits: {recon.TotalCredits:F2}, NetDiff: {recon.NetDiff:F2}, Balanced: {recon.IsBalanced}");
        Assert.True(recon.IsBalanced, "CRITICAL: Double-entry ledger is out of balance!");
        Assert.Equal(0.00m, recon.NetDiff);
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
        Assert.True(res.IsSuccessStatusCode, $"Customer login failed ({(int)res.DoubleSpendConcurrencyTests.csStatusCode}): {body}");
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