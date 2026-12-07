using System.Threading.Tasks;
using Bank.Desktop.Services;
using Bank.Shared.Constants;
using Bank.Shared.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly BranchApiClient _api = new();
    private AiCopilotViewModel? _aiCopilotVm;

    [ObservableProperty] private bool _isAuthenticated;
    [ObservableProperty] private string _employeeName = string.Empty;
    [ObservableProperty] private string _employeeRole = string.Empty;
    [ObservableProperty] private string _activeSectionTitle = "Sign In";
    [ObservableProperty] private ViewModelBase? _currentPage;
    [ObservableProperty] private bool _canAccessTeller;
    [ObservableProperty] private bool _canAccessCompliance;
    [ObservableProperty] private bool _canAccessAudit;
    [ObservableProperty] private bool _isSystemAdmin;
    [ObservableProperty] private bool _isOverviewActive;
    [ObservableProperty] private bool _isTellerActive;
    [ObservableProperty] private bool _isKycActive;
    [ObservableProperty] private bool _isFreezeActive;
    [ObservableProperty] private bool _isAuditActive;
    [ObservableProperty] private bool _isStaffActive;
    [ObservableProperty] private bool _isAiActive;
    [ObservableProperty] private bool _isProfileReviewActive;
    [ObservableProperty] private bool _isSupportChatActive;

    public string WindowTitle => $"{DomainConstants.BankBrandName} — Branch Workstation";
    public LoginViewModel LoginVm { get; }

    public MainViewModel()
    {
        LoginVm = new LoginViewModel(_api, OnAuthenticated);
        CurrentPage = LoginVm;
    }

    private void OnAuthenticated(AuthTokenResponse session)
    {
        EmployeeName = session.FullName;
        EmployeeRole = session.Role;
        IsAuthenticated = true;

        IsSystemAdmin = session.Role == "SYSTEM_ADMIN";
        CanAccessTeller = session.Role is "BRANCH_TELLER" or "SYSTEM_ADMIN";
        CanAccessCompliance = session.Role is "COMPLIANCE_OFFICER" or "SYSTEM_ADMIN";
        CanAccessAudit = session.Role is "COMPLIANCE_OFFICER" or "SYSTEM_ADMIN";

        NavigateOverview();
    }

    private void SetActiveTab(string tab)
    {
        IsOverviewActive = tab == "overview";
        IsTellerActive = tab == "teller";
        IsKycActive = tab == "kyc";
        IsFreezeActive = tab == "freeze";
        IsAuditActive = tab == "audit";
        IsStaffActive = tab == "staff";
        IsAiActive = tab == "ai";
        IsSupportChatActive = tab == "supportChat";
        IsProfileReviewActive = tab == "profileReview";
    }

    private void NavigateByKey(string key)
    {
        switch (key)
        {
            case "teller": NavigateTeller(); break;
            case "kyc": NavigateKyc(); break;
            case "freeze": NavigateFreeze(); break;
            case "audit": NavigateAudit(); break;
            case "staff": NavigateStaff(); break;
            case "ai": NavigateAi(); break;
            default: NavigateOverview(); break;
        }
    }

    [RelayCommand]
    private void NavigateOverview()
    {
        SetActiveTab("overview");
        ActiveSectionTitle = "BD-00 • Branch Executive Overview";
        var vm = new OverviewViewModel(_api, EmployeeName, EmployeeRole, CanAccessTeller, CanAccessCompliance, IsSystemAdmin, NavigateByKey);
        CurrentPage = vm;
        _ = vm.RefreshMetricsCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private void NavigateTeller()
    {
        if (!CanAccessTeller) return;
        SetActiveTab("teller");
        ActiveSectionTitle = "BD-03 • Teller Cash Counter";
        CurrentPage = new TellerCounterViewModel(_api);
    }

    [RelayCommand]
    private void NavigateKyc()
    {
        if (!CanAccessCompliance) return;
        SetActiveTab("kyc");
        ActiveSectionTitle = "BD-04 • KYC Verification Queue";
        var vm = new KycQueueViewModel(_api);
        CurrentPage = vm;
        _ = vm.RefreshQueueCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private void NavigateFreeze()
    {
        if (!CanAccessCompliance) return;
        SetActiveTab("freeze");
        ActiveSectionTitle = "BD-05 • Account Hold & Freeze Control";
        CurrentPage = new AccountFreezeViewModel(_api);
    }

    [RelayCommand]
    private void NavigateAudit()
    {
        if (!CanAccessAudit) return;
        SetActiveTab("audit");
        ActiveSectionTitle = "BD-06 • Ledger Reconciliation & Audit Console";
        var vm = new AuditConsoleViewModel(_api, IsSystemAdmin);
        CurrentPage = vm;
        _ = vm.LoadAuditLogsCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private void NavigateStaff()
    {
        if (!IsSystemAdmin) return;
        SetActiveTab("staff");
        ActiveSectionTitle = "BD-07 • Staff Management";
        var vm = new StaffManagementViewModel(_api);
        CurrentPage = vm;
        _ = vm.LoadEmployeesCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private void NavigateAi()
    {
        SetActiveTab("ai");
        ActiveSectionTitle = "BD-08 • Smart AI Copilot";
        _aiCopilotVm ??= new AiCopilotViewModel(_api);
        CurrentPage = _aiCopilotVm;
    }

    [RelayCommand]
    private void ToggleTheme() => Prefs.ToggleTheme();

    [RelayCommand]
    private void CycleFontScale() => Prefs.CycleFontScale();

    [RelayCommand]
    private void ToggleLanguage() => Loc.ToggleLanguage();

    [RelayCommand]
    private async Task LogoutAsync()
    {
        _aiCopilotVm?.CancelActiveRequest();
        _aiCopilotVm = null;

        await _api.LogoutAsync();

        IsAuthenticated = false;
        EmployeeName = string.Empty;
        EmployeeRole = string.Empty;
        CanAccessTeller = false;
        CanAccessCompliance = false;
        CanAccessAudit = false;
        IsSystemAdmin = false;
        SetActiveTab(string.Empty);
        ActiveSectionTitle = "Sign In";
        CurrentPage = LoginVm;
    }

    [RelayCommand]
    private void NavigateProfileReview()
    {
        if (!CanAccessCompliance) return;
        SetActiveTab("profileReview");
        ActiveSectionTitle = "BD-09 • Profile Re-Verification Queue";
        var vm = new ProfileReviewViewModel(_api);
        CurrentPage = vm;
        _ = vm.LoadQueueCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private void NavigateSupportChat()
    {
        SetActiveTab("supportChat");
        ActiveSectionTitle = "BD-10 • Customer Support Live Chat";
        var vm = new SupportChatViewModel(_api);
        CurrentPage = vm;
        _ = vm.RefreshAllCommand.ExecuteAsync(null);
    }
}