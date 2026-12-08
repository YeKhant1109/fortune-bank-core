using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Bank.Shared.Constants;
using Bank.Shared.Contracts;

namespace Bank.Desktop.Services;

public sealed record ApiResult<T>(bool IsSuccess, int StatusCode, T? Data, string? ErrorMessage);

public sealed class BranchApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public string BaseUrl { get; private set; } = "https://fortune-bank-api.onrender.com";
    public AuthTokenResponse? ActiveSession { get; private set; }

    public void SetBaseUrl(string url) => BaseUrl = url.Trim().TrimEnd('/');

    public void SetSession(AuthTokenResponse? session)
    {
        ActiveSession = session;
        _http.DefaultRequestHeaders.Authorization = session is null
            ? null
            : new AuthenticationHeaderValue("Bearer", session.AccessToken);
    }

    // --- BD-01 / BD-02: Employee Auth ---
    public async Task<ApiResult<AuthTokenResponse>> LoginAsync(string username, string password)
    {
        var result = await PostAsync<EmployeeLoginRequest, AuthTokenResponse>(
            $"/{DomainConstants.Routes.BranchPrefix}/auth/login",
            new EmployeeLoginRequest(username, password));

        if (result.IsSuccess && result.Data is not null)
            SetSession(result.Data);

        return result;
    }

    public async Task LogoutAsync()
    {
        try
        {
            if (ActiveSession is not null)
                await _http.PostAsync($"{BaseUrl}/{DomainConstants.Routes.BranchPrefix}/auth/logout", null);
        }
        catch
        {
            // Clear local session even if server is unreachable
        }
        finally
        {
            SetSession(null);
        }
    }

    // --- BD-03: Teller Operations ---
    public Task<ApiResult<CustomerAccountSummaryDto>> LookupCustomerAsTellerAsync(string query) =>
        GetAsync<CustomerAccountSummaryDto>(
            $"/{DomainConstants.Routes.BranchPrefix}/customers/lookup?query={Uri.EscapeDataString(query.Trim())}");

    public Task<ApiResult<TellerCashReceiptResponse>> PostCashDepositAsync(TellerCashOperationRequest req) =>
        PostAsync<TellerCashOperationRequest, TellerCashReceiptResponse>(
            $"/{DomainConstants.Routes.BranchPrefix}/cash/deposit", req);

    public Task<ApiResult<TellerCashReceiptResponse>> PostCashWithdrawalAsync(TellerCashOperationRequest req) =>
        PostAsync<TellerCashOperationRequest, TellerCashReceiptResponse>(
            $"/{DomainConstants.Routes.BranchPrefix}/cash/withdraw", req);

    // --- BD-04 / BD-05: Compliance Operations ---
    public Task<ApiResult<List<PendingKycItemDto>>> GetPendingKycAsync() =>
        GetAsync<List<PendingKycItemDto>>($"/{DomainConstants.Routes.CompliancePrefix}/kyc/pending");

    public Task<ApiResult<JsonElement>> SubmitKycDecisionAsync(Guid kycId, KycDecisionRequest req) =>
        PostAsync<KycDecisionRequest, JsonElement>(
            $"/{DomainConstants.Routes.CompliancePrefix}/kyc/{kycId}/decision", req);

    public Task<ApiResult<CustomerAccountSummaryDto>> LookupAccountAsComplianceAsync(string query) =>
        GetAsync<CustomerAccountSummaryDto>(
            $"/{DomainConstants.Routes.CompliancePrefix}/accounts/lookup?query={Uri.EscapeDataString(query.Trim())}");

    public Task<ApiResult<JsonElement>> ToggleAccountFreezeAsync(string accountNumber, AccountFreezeRequest req) =>
        PostAsync<AccountFreezeRequest, JsonElement>(
            $"/{DomainConstants.Routes.CompliancePrefix}/accounts/{Uri.EscapeDataString(accountNumber.Trim())}/status", req);

    // --- BD-06: Audit & Ledger Reconciliation ---
    public Task<ApiResult<List<AuditLogItemDto>>> GetAuditLogsAsync(int limit = 100) =>
        GetAsync<List<AuditLogItemDto>>($"/{DomainConstants.Routes.AdminPrefix}/audit-logs?limit={limit}");

    public Task<ApiResult<JournalDetailDto>> GetJournalDetailAsync(Guid journalId) =>
        GetAsync<JournalDetailDto>($"/{DomainConstants.Routes.AdminPrefix}/journals/{journalId}");

    public Task<ApiResult<ReconciliationReportDto>> RunReconciliationAsync() =>
        GetAsync<ReconciliationReportDto>($"/{DomainConstants.Routes.AdminPrefix}/reconciliation");

        // --- BD-00: Branch Executive Overview ---
    public Task<ApiResult<BranchOverviewDto>> GetBranchOverviewAsync() =>
        GetAsync<BranchOverviewDto>($"/{DomainConstants.Routes.AdminPrefix}/overview");

    // --- BD-07: Staff Management (SYSTEM_ADMIN) ---
    public Task<ApiResult<List<EmployeeSummaryDto>>> GetEmployeesAsync() =>
        GetAsync<List<EmployeeSummaryDto>>($"/{DomainConstants.Routes.AdminPrefix}/employees");

    public Task<ApiResult<JsonElement>> CreateEmployeeAsync(CreateEmployeeRequest req) =>
        PostAsync<CreateEmployeeRequest, JsonElement>($"/{DomainConstants.Routes.AdminPrefix}/employees", req);

    public Task<ApiResult<JsonElement>> ToggleEmployeeStatusAsync(Guid employeeId, ToggleEmployeeStatusRequest req) =>
        PostAsync<ToggleEmployeeStatusRequest, JsonElement>(
            $"/{DomainConstants.Routes.AdminPrefix}/employees/{employeeId}/status", req);

    // --- BD-08: Sanitized Smart AI Read-Only Context ---
    public Task<ApiResult<List<AiAccountBriefDto>>> GetAiAccountsDirectoryAsync() =>
        GetAsync<List<AiAccountBriefDto>>($"/{DomainConstants.Routes.AdminPrefix}/ai/accounts");

    public Task<ApiResult<AiCustomerContextDto>> GetAiCustomerContextAsync(string query) =>
        GetAsync<AiCustomerContextDto>(
            $"/{DomainConstants.Routes.AdminPrefix}/ai/customer-context?query={Uri.EscapeDataString(query.Trim())}");

    // --- BD-09: Profile Change & Photo Re-Verification ---
    public Task<ApiResult<List<ProfileChangeQueueItemDto>>> GetPendingProfileRequestsAsync() =>
        GetAsync<List<ProfileChangeQueueItemDto>>($"/{DomainConstants.Routes.AdminPrefix}/profile-requests/pending");

    public Task<ApiResult<JsonElement>> ReviewProfileRequestAsync(Guid requestId, ReviewProfileChangeRequest req) =>
        PostAsync<ReviewProfileChangeRequest, JsonElement>(
            $"/{DomainConstants.Routes.AdminPrefix}/profile-requests/{requestId}/review", req);

    // --- BD-10: Customer Support Live Chat ---
    public Task<ApiResult<List<SupportThreadSummaryDto>>> GetSupportThreadsAsync() =>
        GetAsync<List<SupportThreadSummaryDto>>($"/{DomainConstants.Routes.AdminPrefix}/support/threads");

    public Task<ApiResult<List<SupportMessageDto>>> GetSupportMessagesAsync(Guid customerId) =>
        GetAsync<List<SupportMessageDto>>($"/{DomainConstants.Routes.AdminPrefix}/support/threads/{customerId}/messages");

    public Task<ApiResult<SupportMessageDto>> SendSupportReplyAsync(Guid customerId, string messageText) =>
        PostAsync<SendSupportMessageRequest, SupportMessageDto>(
            $"/{DomainConstants.Routes.AdminPrefix}/support/threads/{customerId}/messages",
            new SendSupportMessageRequest(messageText));

    // --- Shared Request Helpers ---
    private async Task<ApiResult<T>> GetAsync<T>(string relativePath)
    {
        try
        {
            using var res = await _http.GetAsync($"{BaseUrl}{relativePath}");
            return await ParseResponseAsync<T>(res);
        }
        catch (Exception ex)
        {
            return new ApiResult<T>(false, 0, default, $"Connection error: {ex.Message}");
        }
    }

    private async Task<ApiResult<TResp>> PostAsync<TReq, TResp>(string relativePath, TReq body)
    {
        try
        {
            using var res = await _http.PostAsJsonAsync($"{BaseUrl}{relativePath}", body, JsonOptions);
            return await ParseResponseAsync<TResp>(res);
        }
        catch (Exception ex)
        {
            return new ApiResult<TResp>(false, 0, default, $"Connection error: {ex.Message}");
        }
    }

    private static async Task<ApiResult<T>> ParseResponseAsync<T>(HttpResponseMessage res)
    {
        var raw = await res.Content.ReadAsStringAsync();
        if (res.IsSuccessStatusCode)
        {
            var data = string.IsNullOrWhiteSpace(raw) ? default : JsonSerializer.Deserialize<T>(raw, JsonOptions);
            return new ApiResult<T>(true, (int)res.StatusCode, data, null);
        }

        string message = $"HTTP {(int)res.StatusCode}";
        try
        {
            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("error", out var errProp))
                message = errProp.GetString() ?? message;
            else if (doc.RootElement.TryGetProperty("title", out var titleProp))
                message = titleProp.GetString() ?? message;
        }
        catch
        {
            if (!string.IsNullOrWhiteSpace(raw)) message = raw;
        }

        return new ApiResult<T>(false, (int)res.StatusCode, default, message);
    }
}