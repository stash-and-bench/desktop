using System.ComponentModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Backup;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase
{
    private readonly IDatabaseOperationState _databaseState;

    public MainWindowViewModel(
        NavigationViewModel navigation,
        ModelKitDatabaseOptions databaseOptions,
        IDatabaseOperationState databaseState,
        BackupViewModel backup)
    {
        Navigation = navigation;
        DatabasePath = databaseOptions.DatabasePath;
        _databaseState = databaseState;
        Backup = backup;
        _databaseState.Changed += OnDatabaseStateChanged;

        Navigation.PropertyChanged += OnNavigationPropertyChanged;
    }

    public string ApplicationTitle => "Model Kit Manager";

    public string DatabasePath { get; }

    public BackupViewModel Backup { get; }
    public bool IsNormalWorkEnabled => !_databaseState.IsRestoring && !_databaseState.RestartRequired;
    public bool ShowDatabaseOperation => !IsNormalWorkEnabled;
    public bool IsRestoring => _databaseState.IsRestoring && !_databaseState.RestartRequired;
    public bool RestartRequired => _databaseState.RestartRequired;
    public string DatabaseOperationTitle => RestartRequired ? "Restart required" : "Restoring database";
    public string DatabaseOperationMessage => RestartRequired
        ? "Database access is blocked. Close and reopen Model Kit Manager before continuing. Keep the safety backup for recovery."
        : "Waiting for database operations to finish, validating the backup, and preparing replacement. Normal work is paused.";
    public string SafetyBackupLocation => _databaseState.SafetyBackupPath ?? "No safety backup has been created yet.";

    private void OnDatabaseStateChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnDatabaseStateChanged(sender, e));
            return;
        }
        OnPropertyChanged(nameof(IsNormalWorkEnabled));
        OnPropertyChanged(nameof(ShowDatabaseOperation));
        OnPropertyChanged(nameof(IsRestoring));
        OnPropertyChanged(nameof(RestartRequired));
        OnPropertyChanged(nameof(DatabaseOperationTitle));
        OnPropertyChanged(nameof(DatabaseOperationMessage));
        OnPropertyChanged(nameof(SafetyBackupLocation));
    }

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
