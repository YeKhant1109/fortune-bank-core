using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Bank.Desktop.Services;
using Bank.Shared.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public partial class StaffManagementViewModel(BranchApiClient api) : ViewModelBase
{
    [ObservableProperty] private EmployeeSummaryDto? _selectedEmployee;
    [ObservableProperty] private string _newUsername = string.Empty;
    [ObservableProperty] private string _newFullName = string.Empty;
    [ObservableProperty] private string _newPassword = string.Empty;
    [ObservableProperty] private string _selectedRole = "BRANCH_TELLER";
    [ObservableProperty] private string _statusBanner = string.Empty;
    [ObservableProperty] private bool _isBusy;

    public IReadOnlyList<string> AvailableRoles { get; } =
        ["BRANCH_TELLER", "COMPLIANCE_OFFICER", "SYSTEM_ADMIN"];

    public ObservableCollection<EmployeeSummaryDto> Employees { get; } = [];

    [RelayCommand]
    private async Task LoadEmployeesAsync()
    {
        IsBusy = true;
        try
        {
            var res = await api.GetEmployeesAsync();
            if (!res.IsSuccess || res.Data is null)
            {
                StatusBanner = res.ErrorMessage ?? "Failed to load employee directory.";
                return;
            }

            Employees.Clear();
            foreach (var emp in res.Data)
                Employees.Add(emp);

            StatusBanner = $"Loaded {Employees.Count} branch employee account(s).";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CreateEmployeeAsync()
    {
        if (string.IsNullOrWhiteSpace(NewUsername) ||
            string.IsNullOrWhiteSpace(NewFullName) ||
            NewPassword.Length < 8)
        {
            StatusBanner = "Enter username, full name, and a password of at least 8 characters.";
            return;
        }

        IsBusy = true;
        try
        {
            var req = new CreateEmployeeRequest(
                NewUsername.Trim(),
                NewFullName.Trim(),
                NewPassword,
                SelectedRole);

            var res = await api.CreateEmployeeAsync(req);
            if (!res.IsSuccess)
            {
                StatusBanner = res.ErrorMessage ?? "Could not create employee.";
                return;
            }

            var createdUser = NewUsername.Trim();
            NewUsername = string.Empty;
            NewFullName = string.Empty;
            NewPassword = string.Empty;

            await LoadEmployeesAsync();
            StatusBanner = $"Created employee '{createdUser}' ({SelectedRole}) with Argon2id password hash.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ToggleSelectedStatusAsync()
    {
        if (SelectedEmployee is null)
        {
            StatusBanner = "Select an employee from the directory first.";
            return;
        }

        IsBusy = true;
        try
        {
            var nextActive = !SelectedEmployee.IsActive;
            var targetName = SelectedEmployee.Username;

            var res = await api.ToggleEmployeeStatusAsync(
                SelectedEmployee.Id,
                new ToggleEmployeeStatusRequest(nextActive));

            if (!res.IsSuccess)
            {
                StatusBanner = res.ErrorMessage ?? "Could not update employee status.";
                return;
            }

            await LoadEmployeesAsync();
            StatusBanner = nextActive
                ? $"Re-activated employee '{targetName}'."
                : $"Deactivated employee '{targetName}' (future logins blocked & audited).";
        }
        finally
        {
            IsBusy = false;
        }
    }
}