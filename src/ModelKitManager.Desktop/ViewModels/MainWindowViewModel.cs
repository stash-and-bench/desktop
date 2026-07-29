using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase
{
    public MainWindowViewModel(
        NavigationViewModel navigation,
        ModelKitDatabaseOptions databaseOptions)
    {
        Navigation = navigation;
        DatabasePath = databaseOptions.DatabasePath;

        Navigation.PropertyChanged += OnNavigationPropertyChanged;
    }

    public string ApplicationTitle => "Model Kit Manager";

    public string DatabasePath { get; }

    public NavigationViewModel Navigation { get; }

    public PageViewModelBase? CurrentPage => Navigation.CurrentPage;

    public IRelayCommand NavigateToKitsCommand => Navigation.NavigateToKitsCommand;

    public IRelayCommand NavigateToSummaryCommand => Navigation.NavigateToSummaryCommand;

    public IRelayCommand NavigateToAddKitCommand => Navigation.NavigateToAddKitCommand;

    public IRelayCommand NavigateToLookupsCommand => Navigation.NavigateToLookupsCommand;

    public IRelayCommand NavigateToToolsCommand => Navigation.NavigateToToolsCommand;

    public IRelayCommand NavigateToConsumablesCommand =>
        Navigation.NavigateToConsumablesCommand;

    public IRelayCommand NavigateToMaintenanceDueCommand =>
        Navigation.NavigateToMaintenanceDueCommand;

    public IRelayCommand NavigateToImportCommand => Navigation.NavigateToImportCommand;

    public IRelayCommand NavigateToExportCommand => Navigation.NavigateToExportCommand;

    public IRelayCommand NavigateToBackupCommand => Navigation.NavigateToBackupCommand;

    public IRelayCommand NavigateToSettingsCommand => Navigation.NavigateToSettingsCommand;

    private void OnNavigationPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NavigationViewModel.CurrentPage))
        {
            OnPropertyChanged(nameof(CurrentPage));
        }
    }
}
