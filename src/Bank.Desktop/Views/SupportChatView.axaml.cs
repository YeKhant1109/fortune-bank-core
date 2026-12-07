using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Bank.Desktop.ViewModels;

namespace Bank.Desktop.Views;

public partial class SupportChatView : UserControl
{
    private DispatcherTimer? _pollTimer;

    public SupportChatView() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _pollTimer.Tick += async (_, _) =>
        {
            if (DataContext is SupportChatViewModel vm)
                await vm.RefreshAllAsync();
        };
        _pollTimer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _pollTimer?.Stop();
        _pollTimer = null;
        base.OnDetachedFromVisualTree(e);
    }
}