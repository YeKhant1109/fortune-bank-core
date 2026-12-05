using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Bank.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Bank.Desktop.ViewModels;

public sealed record ChatMessageItem(string Sender, string Content, bool IsUser, string Timestamp);

public partial class AiCopilotViewModel : ViewModelBase
{
    private readonly BranchAiService _ai;
    private CancellationTokenSource? _activeRequestCts;

    [ObservableProperty] private string _promptInput = string.Empty;
    [ObservableProperty] private bool _useLocalOllama = true;
    [ObservableProperty] private string _ollamaModel = "qwen3.5:9b";
    [ObservableProperty] private string _loadingText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendPromptCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopGenerationCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshModelsCommand))]
    private bool _isBusy;

    public ObservableCollection<string> AvailableModels { get; } = ["qwen3.5:9b"];
    public ObservableCollection<ChatMessageItem> Messages { get; } = [];

    public AiCopilotViewModel(BranchApiClient api)
    {
        _ai = new BranchAiService(api);
        Messages.Add(new ChatMessageItem(
            "Fortune AI",
            "Ready with qwen3.5:9b. Ask about branch liquidity, audit risks, pending KYC, or ledger parity.",
            IsUser: false,
            Timestamp: DateTime.Now.ToString("HH:mm")));

        _ = RefreshModelsAsync();
    }

    private bool CanSendPrompt(string? _) => !IsBusy;
    private bool CanStopGeneration() => IsBusy;
    private bool CanRefreshModels() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRefreshModels))]
    private async Task RefreshModelsAsync()
    {
        var installed = await _ai.GetInstalledModelsAsync();
        if (installed.Count == 0) return;

        var current = OllamaModel;
        AvailableModels.Clear();
        foreach (var model in installed)
            AvailableModels.Add(model);

        if (AvailableModels.Contains(current))
            OllamaModel = current;
        else if (AvailableModels.Contains("qwen3.5:9b"))
            OllamaModel = "qwen3.5:9b";
        else
            OllamaModel = AvailableModels[0];
    }

    [RelayCommand(CanExecute = nameof(CanSendPrompt))]
    private async Task SendPromptAsync(string? quickPrompt = null)
    {
        // Strict single-request guard: ignore any second request while busy
        if (IsBusy) return;

        var query = string.IsNullOrWhiteSpace(quickPrompt) ? PromptInput.Trim() : quickPrompt.Trim();
        if (string.IsNullOrWhiteSpace(query)) return;

        if (string.IsNullOrWhiteSpace(quickPrompt))
            PromptInput = string.Empty;

        Messages.Add(new ChatMessageItem("You", query, IsUser: true, DateTime.Now.ToString("HH:mm")));

        _activeRequestCts?.Dispose();
        _activeRequestCts = new CancellationTokenSource();

        IsBusy = true;
        LoadingText = UseLocalOllama
            ? $"Fortune AI is thinking with {OllamaModel}... (new questions locked until finished or stopped)"
            : "Analyzing live Fortune Bank ledger telemetry...";

        try
        {
            var reply = await _ai.AskAsync(
                query,
                UseLocalOllama,
                OllamaModel,
                Loc.LanguageCode,
                _activeRequestCts.Token);

            Messages.Add(new ChatMessageItem("Fortune AI", reply, IsUser: false, DateTime.Now.ToString("HH:mm")));
        }
        catch (OperationCanceledException)
        {
            var stoppedMsg = Loc.LanguageCode == "MY"
                ? "AI ဖြေကြားမှုကို ရပ်တန့်လိုက်ပါပြီ။ မေးခွန်းအသစ် မေးမြန်းနိုင်ပါသည်။"
                : "Generation stopped. You can now ask a new question.";

            Messages.Add(new ChatMessageItem("Fortune AI", stoppedMsg, IsUser: false, DateTime.Now.ToString("HH:mm")));
        }
        finally
        {
            _activeRequestCts?.Dispose();
            _activeRequestCts = null;
            LoadingText = string.Empty;
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStopGeneration))]
    private void StopGeneration()
    {
        if (!IsBusy) return;
        LoadingText = "Stopping AI generation...";
        _activeRequestCts?.Cancel();
    }

    public void CancelActiveRequest() => _activeRequestCts?.Cancel();
}