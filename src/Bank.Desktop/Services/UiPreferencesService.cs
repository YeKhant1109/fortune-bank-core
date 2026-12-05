using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Bank.Desktop.Services;

public sealed partial class UiPreferencesService : ObservableObject
{
    public static UiPreferencesService Instance { get; } = new();

    [ObservableProperty] private bool _isDarkMode;
    [ObservableProperty] private string _fontScaleLabel = "A"; // A- (Small), A (Normal), A+ (Large)

    public string ThemeToggleLabel => IsDarkMode ? "Light" : "Dark";

    public void ToggleTheme()
    {
        IsDarkMode = !IsDarkMode;
        if (Application.Current is not null)
            Application.Current.RequestedThemeVariant = IsDarkMode ? ThemeVariant.Dark : ThemeVariant.Light;

        OnPropertyChanged(nameof(ThemeToggleLabel));
    }

    public void SetFontScale(string scale)
    {
        if (Application.Current is null) return;

        var (body, muted, h2, h1, kpi, label) = scale switch
        {
            "S" => (12.0, 11.0, 14.0, 19.0, 22.0, "A-"),
            "L" => (16.0, 14.0, 18.0, 25.0, 30.0, "A+"),
            _   => (14.0, 12.0, 16.0, 22.0, 26.0, "A")
        };

        Application.Current.Resources["BodyFontSize"] = body;
        Application.Current.Resources["MutedFontSize"] = muted;
        Application.Current.Resources["H2FontSize"] = h2;
        Application.Current.Resources["H1FontSize"] = h1;
        Application.Current.Resources["KpiFontSize"] = kpi;
        FontScaleLabel = label;
    }

    public void CycleFontScale()
    {
        var next = FontScaleLabel switch
        {
            "A-" => "M",
            "A"  => "L",
            _    => "S"
        };
        SetFontScale(next);
    }
}