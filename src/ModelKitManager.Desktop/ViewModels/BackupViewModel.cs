using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Backup;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class BackupViewModel : PageViewModelBase
{
    private readonly IDatabaseBackupService _backupService;
    private readonly IDatabaseBackupLocationProvider _locationProvider;

    [ObservableProperty]
    private string databaseLocation = string.Empty;

    [ObservableProperty]
    private string backupDestinationLocation = string.Empty;

    [ObservableProperty]
    private string backupDestinationDescription = string.Empty;

    [ObservableProperty]
    private string lastBackupResultMessage = "No backup has been run yet.";

    [ObservableProperty]
    private bool isBusy;

    public BackupViewModel(
        IDatabaseBackupService backupService,
        IDatabaseBackupLocationProvider locationProvider)
        : base("Backup", "Local data protection")
    {
        _backupService = backupService;
        _locationProvider = locationProvider;

        RefreshLocations();
    }

    [RelayCommand(CanExecute = nameof(CanBackUpToOneDrive))]
    private async Task BackUpToOneDriveAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        LastBackupResultMessage = "Creating backup";

        try
        {
            RefreshLocations();

            var result = await _backupService.BackupAsync(cancellationToken);
            LastBackupResultMessage = result.Succeeded && !string.IsNullOrWhiteSpace(result.BackupPath)
                ? $"Backup created at {result.BackupPath}"
                : result.Message;
        }
        catch (OperationCanceledException)
        {
            LastBackupResultMessage = "Backup canceled";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanBackUpToOneDrive()
    {
        return !IsBusy;
    }

    private void RefreshLocations()
    {
        var locations = _locationProvider.GetLocations();

        DatabaseLocation = locations.DatabasePath;
        BackupDestinationLocation = string.IsNullOrWhiteSpace(locations.BackupDestinationPath)
            ? "Backup destination unavailable"
            : locations.BackupDestinationPath;
        BackupDestinationDescription = locations.BackupDestinationDescription;
    }

    partial void OnIsBusyChanged(bool value)
    {
        BackUpToOneDriveCommand.NotifyCanExecuteChanged();
    }
}
