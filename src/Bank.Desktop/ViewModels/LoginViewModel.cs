using System;
using System.Threading.Tasks;
using Bank.Desktop.Services;
using Bank.Shared.Constants;
using Bank.Shared.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    private readonly BranchApiClient _api;
    private readonly Action<AuthTokenResponse> _onLoginSuccess;

    [ObservableProperty] private string _apiBaseUrl;
    [ObservableProperty] private string _username = "teller01";
    [ObservableProperty] private string _password = string.Empty;
    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private bool _isBusy;

    public string BrandHeading => $"{DomainConstants.BankBrandName} ({DomainConstants.BankShortCode})";

    public LoginViewModel(BranchApiClient api, Action<AuthTokenResponse> onLoginSuccess)
    {
        _api = api;
        _onLoginSuccess = onLoginSuccess;
        _apiBaseUrl = api.BaseUrl;
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        ErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Enter both employee username and password.";
            return;
        }

        IsBusy = true;
        try
        {
            _api.SetBaseUrl(ApiBaseUrl);
            var res = await _api.LoginAsync(Username.Trim(), Password);

            if (!res.IsSuccess || res.Data is null)
            {
                ErrorMessage = res.ErrorMessage ?? "Authentication failed.";
                return;
            }

            Password = string.Empty;
            _onLoginSuccess(res.Data);
        }
        finally
        {
            IsBusy = false;
        }
    }
}