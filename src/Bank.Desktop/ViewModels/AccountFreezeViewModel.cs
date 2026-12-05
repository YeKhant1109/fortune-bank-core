using System.Threading.Tasks;
using Bank.Desktop.Services;
using Bank.Shared.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public partial class AccountFreezeViewModel(BranchApiClient api) : ViewModelBase
{
    [ObservableProperty] private string _searchQuery = "1000-0001";
    [ObservableProperty] private CustomerAccountSummaryDto? _account;
    [ObservableProperty] private string _complianceReason = string.Empty;
    [ObservableProperty] private string _statusBanner = string.Empty;
    [ObservableProperty] private bool _isBusy;

    [RelayCommand]
    private async Task SearchAccountAsync()
    {
        StatusBanner = string.Empty;
        if (string.IsNullOrWhiteSpace(SearchQuery))
        {
            StatusBanner = "Enter an account number, email, or phone.";
            return;
        }

        IsBusy = true;
        try
        {
            var res = await api.LookupAccountAsComplianceAsync(SearchQuery);
            if (!res.IsSuccess || res.Data is null)
            {
                Account = null;
                StatusBanner = res.ErrorMessage ?? "Account not found.";
                return;
            }

            Account = res.Data;
            StatusBanner = $"Account {Account.AccountNumber} is currently {Account.AccountStatus}.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task FreezeAccountAsync() => SetFreezeAsync(freeze: true);

    [RelayCommand]
    private Task UnfreezeAccountAsync() => SetFreezeAsync(freeze: false);

   private async Task SetFreezeAsync(bool freeze)
    {
        if (Account is null)
        {
            StatusBanner = "Search and load an account first.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ComplianceReason))
        {
            StatusBanner = "Enter a mandatory compliance justification before changing account hold status.";
            return;
        }

        IsBusy = true;
        try
        {
            var res = await api.ToggleAccountFreezeAsync(
                Account.AccountNumber,
                new AccountFreezeRequest(freeze, ComplianceReason.Trim()));

            if (!res.IsSuccess)
            {
                StatusBanner = res.ErrorMessage ?? "Status change failed.";
                return;
            }

            var newStatus = freeze ? "FROZEN" : "ACTIVE";
            Account = Account with { AccountStatus = newStatus };
            ComplianceReason = string.Empty;
            StatusBanner = $"Account {Account.AccountNumber} updated to {newStatus} and recorded in security_audit_logs.";
        }
        catch (System.Exception ex)
        {
            StatusBanner = $"Unexpected error: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}