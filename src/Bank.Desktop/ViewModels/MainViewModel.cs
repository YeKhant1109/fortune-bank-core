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

    [ObservableProperty] private bool _isAuthenticated;
    [ObservableProperty] private string _employeeName = string.Empty;
    [ObservableProperty] private string _employeeRole = string.Empty;
    [ObservableProperty] private string _activeSectionTitle = "Sign In";
    [ObservableProperty] private ViewModelBase? _currentPage;

    [ObservableProperty] private bool _canAccessTeller;
    [ObservableProperty] private bool _canAccessCompliance;
    [ObservableProperty] private bool _canAccessAudit;
    [ObservableProperty] private bool _isSystemAdmin;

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

        // Land directly on the actor's primary screen
        if (CanAccessTeller)
            NavigateTeller();
        else if (CanAccessCompliance)
            NavigateKyc();
    }

    [RelayCommand]
    private void NavigateTeller()
    {
        if (!CanAccessTeller) return;
        ActiveSectionTitle = "BD-03 • Teller Cash Counter";
        CurrentPage = new TellerCounterViewModel(_api);
    }

    [RelayCommand]
    private void NavigateKyc()
    {
        if (!CanAccessCompliance) return;
        ActiveSectionTitle = "BD-04 • KYC Verification Queue";
        var vm = new KycQueueViewModel(_api);
        CurrentPage = vm;
        _ = vm.RefreshQueueCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private void NavigateFreeze()
    {
        if (!CanAccessCompliance) return;
        ActiveSectionTitle = "BD-05 • Account Hold & Freeze Control";
        CurrentPage = new AccountFreezeViewModel(_api);
    }

    [RelayCommand]
    private void NavigateAudit()
    {
        if (!CanAccessAudit) return;
        ActiveSectionTitle = "BD-06 • Ledger Reconciliation & Audit Console";
        var vm = new AuditConsoleViewModel(_api, IsSystemAdmin);
        CurrentPage = vm;
        _ = vm.LoadAuditLogsCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        await _api.LogoutAsync();

        IsAuthenticated = false;
        EmployeeName = string.Empty;
        EmployeeRole = string.Empty;
        CanAccessTeller = false;
        CanAccessCompliance = false;
        CanAccessAudit = false;
        IsSystemAdmin = false;
        ActiveSectionTitle = "Sign In";
        CurrentPage = LoginVm;
    }
}