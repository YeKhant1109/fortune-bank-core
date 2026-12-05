using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;
using Bank.Desktop.Services;
using Bank.Shared.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public partial class TellerCounterViewModel(BranchApiClient api) : ViewModelBase
{
    [ObservableProperty] private string _searchQuery = "1000-0001";
    [ObservableProperty] private CustomerAccountSummaryDto? _customer;
    [ObservableProperty] private bool _isDeposit = true;
    [ObservableProperty] private string _amountInput = "100.00";
    [ObservableProperty] private string _description = "Branch counter cash transaction";
    [ObservableProperty] private bool _isConfirmed;
    [ObservableProperty] private string _statusBanner = string.Empty;
    [ObservableProperty] private bool _isError;
    [ObservableProperty] private bool _isBusy;

    public ObservableCollection<TellerCashReceiptResponse> SessionReceipts { get; } = [];

    [RelayCommand]
    private async Task SearchCustomerAsync()
    {
        StatusBanner = string.Empty;
        IsError = false;
        IsConfirmed = false;

        if (string.IsNullOrWhiteSpace(SearchQuery))
        {
            SetStatus("Enter an account number, email, or phone number.", true);
            return;
        }

        IsBusy = true;
        try
        {
            var res = await api.LookupCustomerAsTellerAsync(SearchQuery);
            if (!res.IsSuccess || res.Data is null)
            {
                Customer = null;
                SetStatus(res.ErrorMessage ?? "Customer not found.", true);
                return;
            }

            Customer = res.Data;
            SetStatus($"Loaded {Customer.FullName} ({Customer.AccountNumber}).", false);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SubmitCashOperationAsync()
    {
        if (Customer is null)
        {
            SetStatus("Look up a customer account first.", true);
            return;
        }

        if (!IsConfirmed)
        {
            SetStatus("Check the cash verification box before posting to the ledger.", true);
            return;
        }

        if (!decimal.TryParse(AmountInput, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            SetStatus("Enter a valid positive decimal amount (e.g., 250.00).", true);
            return;
        }

        if (string.IsNullOrWhiteSpace(Description))
        {
            SetStatus("Teller narration/description is required.", true);
            return;
        }

        IsBusy = true;
        try
        {
            var req = new TellerCashOperationRequest(Customer.AccountNumber, amount, Description.Trim());
            var res = IsDeposit
                ? await api.PostCashDepositAsync(req)
                : await api.PostCashWithdrawalAsync(req);

            if (!res.IsSuccess || res.Data is null)
            {
                SetStatus(res.ErrorMessage ?? "Cash transaction rejected.", true);
                return;
            }

            SessionReceipts.Insert(0, res.Data);
            Customer = Customer with { Balance = res.Data.CustomerNewBalance };
            IsConfirmed = false;

            SetStatus(
                $"{res.Data.TxType} posted ({res.Data.ReferenceCode}). Customer Balance: {res.Data.CustomerNewBalance:N2} | Vault (GL-CASH-VAULT-001): {res.Data.VaultBalance:N2}",
                false);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetStatus(string msg, bool error)
    {
        StatusBanner = msg;
        IsError = error;
    }
}