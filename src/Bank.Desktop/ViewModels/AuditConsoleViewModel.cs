using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Bank.Desktop.Services;
using Bank.Shared.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public partial class AuditConsoleViewModel(BranchApiClient api, bool isSystemAdmin) : ViewModelBase
{
    [ObservableProperty] private AuditLogItemDto? _selectedLog;
    [ObservableProperty] private string _journalIdInput = string.Empty;
    [ObservableProperty] private JournalDetailDto? _inspectedJournal;
    [ObservableProperty] private ReconciliationReportDto? _reconciliation;
    [ObservableProperty] private string _statusBanner = string.Empty;
    [ObservableProperty] private bool _isBusy;

    public bool IsSystemAdmin { get; } = isSystemAdmin;
    public ObservableCollection<AuditLogItemDto> AuditLogs { get; } = [];

    partial void OnSelectedLogChanged(AuditLogItemDto? value)
    {
        if (value is not null && value.TargetEntity == "transaction_journals" && !string.IsNullOrWhiteSpace(value.TargetId))
            JournalIdInput = value.TargetId;
    }

    [RelayCommand]
    private async Task LoadAuditLogsAsync()
    {
        IsBusy = true;
        try
        {
            var res = await api.GetAuditLogsAsync(100);
            if (!res.IsSuccess || res.Data is null)
            {
                StatusBanner = res.ErrorMessage ?? "Failed to load audit logs.";
                return;
            }

            AuditLogs.Clear();
            foreach (var row in res.Data)
                AuditLogs.Add(row);

            StatusBanner = $"Loaded {AuditLogs.Count} immutable security_audit_logs entries.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task InspectJournalAsync()
    {
        if (!Guid.TryParse(JournalIdInput.Trim(), out var journalId))
        {
            StatusBanner = "Select a transaction_journals audit row or paste a valid Journal UUID.";
            return;
        }

        IsBusy = true;
        try
        {
            var res = await api.GetJournalDetailAsync(journalId);
            if (!res.IsSuccess || res.Data is null)
            {
                InspectedJournal = null;
                StatusBanner = res.ErrorMessage ?? "Journal not found.";
                return;
            }

            InspectedJournal = res.Data;
            StatusBanner = $"Loaded journal {InspectedJournal.ReferenceCode} with {InspectedJournal.Postings.Count} balanced postings.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RunReconciliationAsync()
    {
        if (!IsSystemAdmin) return;

        IsBusy = true;
        try
        {
            var res = await api.RunReconciliationAsync();
            if (!res.IsSuccess || res.Data is null)
            {
                StatusBanner = res.ErrorMessage ?? "Reconciliation failed.";
                return;
            }

            Reconciliation = res.Data;
            StatusBanner = res.Data.IsBalanced
                ? $"LEDGER BALANCED — Debits: ${res.Data.TotalDebits:N2} | Credits: ${res.Data.TotalCredits:N2} | Net Difference: $0.00"
                : $"WARNING: Ledger drift detected (Net Difference: ${res.Data.NetDifference:N2})!";
        }
        finally
        {
            IsBusy = false;
        }
    }
}