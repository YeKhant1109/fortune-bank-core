using Bank.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Bank.Desktop.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    public LocalizationService Loc => LocalizationService.Instance;
    public UiPreferencesService Prefs => UiPreferencesService.Instance;
}