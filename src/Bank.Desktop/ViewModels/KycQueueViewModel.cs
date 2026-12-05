using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Bank.Desktop.Services;
using Bank.Shared.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public partial class KycQueueViewModel(BranchApiClient api) : ViewModelBase
{
    [ObservableProperty] private PendingKycItemDto? _selectedItem;
    [ObservableProperty] private string _reviewNote = string.Empty;
    [ObservableProperty] private string _statusBanner = string.Empty;
    [ObservableProperty] private bool _isBusy;

    public ObservableCollection<PendingKycItemDto> PendingItems { get; } = [];

    [RelayCommand]
    private async Task RefreshQueueAsync()
    {
        IsBusy = true;
        StatusBanner = string.Empty;
        try
        {
            var res = await api.GetPendingKycAsync();
            if (!res.IsSuccess || res.Data is null)
            {
                StatusBanner = res.ErrorMessage ?? "Failed to load KYC queue.";
                return;
            }

            PendingItems.Clear();
            foreach (var item in res.Data)
                PendingItems.Add(item);

            SelectedItem = PendingItems.Count > 0 ? PendingItems[0] : null;
            StatusBanner = $"Loaded {PendingItems.Count} pending KYC application(s).";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task ApproveSelectedAsync() => DecideAsync(approve: true);

    [RelayCommand]
    private Task RejectSelectedAsync() => DecideAsync(approve: false);

    private async Task DecideAsync(bool approve)
    {
        if (SelectedItem is null)
        {
            StatusBanner = "Select a pending KYC application first.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ReviewNote))
        {
            StatusBanner = "A mandatory compliance review note is required.";
            return;
        }

        IsBusy = true;
        try
        {
            var targetName = SelectedItem.FullName;
            var res = await api.SubmitKycDecisionAsync(
                SelectedItem.KycId,
                new KycDecisionRequest(approve, ReviewNote.Trim()));

            if (!res.IsSuccess)
            {
                StatusBanner = res.ErrorMessage ?? "KYC decision failed.";
                return;
            }

            ReviewNote = string.Empty;
            await RefreshQueueAsync();
            StatusBanner = approve
                ? $"APPROVED KYC for {targetName}. Account status is now ACTIVE."
                : $"REJECTED KYC for {targetName}. Decision logged to security_audit_logs.";
        }
        finally
        {
            IsBusy = false;
        }
    }
}