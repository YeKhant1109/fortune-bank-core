using System;
using System.Threading.Tasks;
using Bank.Desktop.Services;
using Bank.Shared.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public partial class OverviewViewModel : ViewModelBase
{
    private readonly BranchApiClient _api;
    private readonly Action<string> _navigate;

    [ObservableProperty] private BranchOverviewDto? _metrics;
    [ObservableProperty] private string _statusBanner = string.Empty;
    [ObservableProperty] private bool _isBusy;

    public string EmployeeName { get; }
    public string EmployeeRole { get; }
    public bool CanAccessTeller { get; }
    public bool CanAccessCompliance { get; }
    public bool IsSystemAdmin { get; }

    public OverviewViewModel(
        BranchApiClient api,
        string employeeName,
        string employeeRole,
        bool canAccessTeller,
        bool canAccessCompliance,
        bool isSystemAdmin,
        Action<string> navigate)
    {
        _api = api;
        EmployeeName = employeeName;
        EmployeeRole = employeeRole;
        CanAccessTeller = canAccessTeller;
        CanAccessCompliance = canAccessCompliance;
        IsSystemAdmin = isSystemAdmin;
        _navigate = navigate;
    }

    [RelayCommand]
    private async Task RefreshMetricsAsync()
    {
        IsBusy = true;
        StatusBanner = string.Empty;
        try
        {
            var res = await _api.GetBranchOverviewAsync();
            if (!res.IsSuccess || res.Data is null)
            {
                StatusBanner = res.ErrorMessage ?? "Could not load live branch metrics.";
                return;
            }

            Metrics = res.Data;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand] private void GoTeller() => _navigate("teller");
    [RelayCommand] private void GoKyc() => _navigate("kyc");
    [RelayCommand] private void GoFreeze() => _navigate("freeze");
    [RelayCommand] private void GoAudit() => _navigate("audit");
    [RelayCommand] private void GoStaff() => _navigate("staff");
}