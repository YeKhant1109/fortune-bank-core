using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Bank.Desktop.Services;
using Bank.Shared.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public partial class ProfileReviewViewModel(BranchApiClient api) : ViewModelBase
{
    [ObservableProperty] private ProfileChangeQueueItemDto? _selectedRequest;
    [ObservableProperty] private Bitmap? _newPhotoBitmap;
    [ObservableProperty] private Bitmap? _nrcPhotoBitmap;
    [ObservableProperty] private string _reviewNote = string.Empty;
    [ObservableProperty] private string _statusBanner = string.Empty;
    [ObservableProperty] private bool _isBusy;

    public ObservableCollection<ProfileChangeQueueItemDto> PendingRequests { get; } = [];

    partial void OnSelectedRequestChanged(ProfileChangeQueueItemDto? value)
    {
        NewPhotoBitmap = DecodeBitmap(value?.NewPhotoBase64);
        NrcPhotoBitmap = DecodeBitmap(value?.NrcPhotoBase64);
    }

    private static Bitmap? DecodeBitmap(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64)) return null;
        try
        {
            var bytes = Convert.FromBase64String(base64);
            using var ms = new MemoryStream(bytes);
            return new Bitmap(ms);
        }
        catch
        {
            return null;
        }
    }

    [RelayCommand]
    private async Task LoadQueueAsync()
    {
        IsBusy = true;
        try
        {
            var res = await api.GetPendingProfileRequestsAsync();
            if (!res.IsSuccess || res.Data is null)
            {
                StatusBanner = res.ErrorMessage ?? "Could not load profile re-verification queue.";
                return;
            }

            PendingRequests.Clear();
            foreach (var item in res.Data)
                PendingRequests.Add(item);

            StatusBanner = $"Loaded {PendingRequests.Count} pending profile re-verification request(s).";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand] private Task ApproveAsync() => SubmitReviewAsync(true);
    [RelayCommand] private Task RejectAsync() => SubmitReviewAsync(false);

    private async Task SubmitReviewAsync(bool approve)
    {
        if (SelectedRequest is null)
        {
            StatusBanner = "Select a customer request from the left queue first.";
            return;
        }

        IsBusy = true;
        try
        {
            var note = string.IsNullOrWhiteSpace(ReviewNote)
                ? (approve ? "Verified photo and identity details against branch records." : "Submitted photo/details do not match NRC records.")
                : ReviewNote.Trim();

            var res = await api.ReviewProfileRequestAsync(
                SelectedRequest.RequestId,
                new ReviewProfileChangeRequest(approve, note));

            if (!res.IsSuccess)
            {
                StatusBanner = res.ErrorMessage ?? "Review submission failed.";
                return;
            }

            var acc = SelectedRequest.AccountNumber;
            ReviewNote = string.Empty;
            SelectedRequest = null;
            await LoadQueueAsync();
            StatusBanner = approve
                ? $"Approved profile update for {acc}. New photo/details applied and account restored to ACTIVE."
                : $"Rejected profile update for {acc}. Original customer data preserved.";
        }
        finally
        {
            IsBusy = false;
        }
    }
}