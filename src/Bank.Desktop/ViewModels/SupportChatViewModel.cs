using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Bank.Desktop.Services;
using Bank.Shared.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public sealed record DesktopChatBubble(
    string SenderName,
    string MessageText,
    string TimeLabel,
    bool IsAgent,
    bool IsCustomer);

public partial class SupportChatViewModel(BranchApiClient api) : ViewModelBase
{
    private bool _isSyncingThreads;
    private Guid? _activeCustomerId;
    private string _lastThreadsSignature = string.Empty;
    private Guid? _lastMessagesCustomerId;
    private Guid? _lastMessageId;
    private int _lastMessageCount;

    [ObservableProperty] private SupportThreadSummaryDto? _selectedThread;
    [ObservableProperty] private bool _hasActiveThread;
    [ObservableProperty] private string _activeCustomerTitle = "Select a customer conversation on the left";
    [ObservableProperty] private string _replyText = string.Empty;
    [ObservableProperty] private string _statusBanner = string.Empty;
    [ObservableProperty] private bool _isSending;

    public ObservableCollection<SupportThreadSummaryDto> Threads { get; } = [];
    public ObservableCollection<DesktopChatBubble> Messages { get; } = [];

    partial void OnSelectedThreadChanged(SupportThreadSummaryDto? value)
    {
        if (_isSyncingThreads) return;

        if (value is not null)
        {
            _activeCustomerId = value.CustomerId;
            HasActiveThread = true;
            ActiveCustomerTitle = $"{value.CustomerName} ({value.AccountNumber})";
            _ = LoadMessagesForActiveAsync(forceReload: true);
        }
        else
        {
            _activeCustomerId = null;
            HasActiveThread = false;
            ActiveCustomerTitle = "Select a customer conversation on the left";
            _lastMessagesCustomerId = null;
            _lastMessageId = null;
            _lastMessageCount = 0;
            Messages.Clear();
        }
    }

    [RelayCommand]
    public async Task RefreshAllAsync()
    {
        var res = await api.GetSupportThreadsAsync();
        if (!res.IsSuccess || res.Data is null) return;

        var newSignature = string.Join("|", res.Data.Select(t => $"{t.CustomerId}:{t.LastMessageAtUtc.Ticks}:{t.UnreadCount}"));
        if (newSignature != _lastThreadsSignature)
        {
            _lastThreadsSignature = newSignature;
            _isSyncingThreads = true;
            try
            {
                Threads.Clear();
                foreach (var t in res.Data)
                    Threads.Add(t);

                if (_activeCustomerId is not null)
                {
                    var match = Threads.FirstOrDefault(t => t.CustomerId == _activeCustomerId);
                    SelectedThread = match;
                    if (match is not null)
                        ActiveCustomerTitle = $"{match.CustomerName} ({match.AccountNumber})";
                }
            }
            finally
            {
                _isSyncingThreads = false;
            }
        }

        if (_activeCustomerId is not null)
            await LoadMessagesForActiveAsync(forceReload: false);
    }

    private async Task LoadMessagesForActiveAsync(bool forceReload)
    {
        if (_activeCustomerId is null) return;
        var targetId = _activeCustomerId.Value;

        var res = await api.GetSupportMessagesAsync(targetId);
        if (!res.IsSuccess || res.Data is null) return;

        var latestId = res.Data.LastOrDefault()?.Id;
        if (!forceReload &&
            _lastMessagesCustomerId == targetId &&
            _lastMessageCount == res.Data.Count &&
            _lastMessageId == latestId)
        {
            return;
        }

        _lastMessagesCustomerId = targetId;
        _lastMessageCount = res.Data.Count;
        _lastMessageId = latestId;

        Messages.Clear();
        foreach (var m in res.Data)
        {
            var isAgent = m.SenderType == "AGENT";
            Messages.Add(new DesktopChatBubble(
                m.SenderName,
                m.MessageText,
                m.CreatedAtUtc.ToLocalTime().ToString("HH:mm"),
                isAgent,
                !isAgent));
        }
    }

    [RelayCommand]
    private async Task SendReplyAsync()
    {
        if (_activeCustomerId is null || string.IsNullOrWhiteSpace(ReplyText)) return;

        IsSending = true;
        try
        {
            var text = ReplyText.Trim();
            var res = await api.SendSupportReplyAsync(_activeCustomerId.Value, text);
            if (!res.IsSuccess)
            {
                StatusBanner = res.ErrorMessage ?? "Failed to send reply.";
                return;
            }

            ReplyText = string.Empty;
            StatusBanner = string.Empty;
            _lastThreadsSignature = string.Empty;
            await RefreshAllAsync();
        }
        finally
        {
            IsSending = false;
        }
    }
}