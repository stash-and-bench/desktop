using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Backup;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class BackupViewModel : PageViewModelBase
{
    private readonly IDatabaseBackupService _backupService;
    private readonly IDatabaseBackupLocationProvider _locationProvider;
    private readonly IDatabaseRestoreService _restoreService;
    private readonly IUserDialogService _dialogService;
    private readonly IDatabaseRestoreFileOpenService _fileOpenService;
    private readonly IDatabaseOperationState _databaseState;

    [ObservableProperty]
    private string databaseLocation = string.Empty;

    [ObservableProperty]
    private string backupDestinationLocation = string.Empty;

    [ObservableProperty]
    private string backupDestinationDescription = string.Empty;

    [ObservableProperty]
    private string lastBackupResultMessage = "No backup has been run yet.";

    [ObservableProperty]
    private string availableBackupsMessage = "Backups have not been loaded yet.";

    [ObservableProperty]
    private BackupFileViewModel? selectedBackup;

    [ObservableProperty]
    private string selectedBackupFilePath = "No backup selected.";

    [ObservableProperty]
    private string lastRestoreResultMessage = "No restore has been run yet.";

    [ObservableProperty]
    private string safetyBackupLocation = "No safety backup has been created.";

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string backupButtonText = "Back up database";

    public BackupViewModel(
        IDatabaseBackupService backupService,
        IDatabaseBackupLocationProvider locationProvider,
        IDatabaseRestoreService restoreService,
        IUserDialogService dialogService,
        IDatabaseRestoreFileOpenService fileOpenService,
        IDatabaseOperationState databaseState)
        : base("Backup", "Local data protection")
    {
        _backupService = backupService;
        _locationProvider = locationProvider;
        _restoreService = restoreService;
        _dialogService = dialogService;
        _fileOpenService = fileOpenService;
        _databaseState = databaseState;

        AvailableBackups = new ObservableCollection<BackupFileViewModel>();

        RefreshLocations();
    }

    public ObservableCollection<BackupFileViewModel> AvailableBackups { get; }

    public Task InitializeAsync()
    {
        return RefreshBackupsAsync(CancellationToken.None);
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

            await LoadAvailableBackupsAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            LastBackupResultMessage = "Backup canceled";
        }
        catch (Exception ex)
        {
            LastBackupResultMessage =
                "Backup failed. No backup file was created.";
            await _dialogService.ShowErrorAsync(
                "Backup failed",
                LastBackupResultMessage,
                ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRunBackupOperation))]
    private async Task RefreshBackupsAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;

        try
        {
            RefreshLocations();
            await LoadAvailableBackupsAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            AvailableBackupsMessage = "Backup refresh canceled";
        }
        catch (Exception ex)
        {
            AvailableBackupsMessage = "Could not load available backups.";
            await _dialogService.ShowErrorAsync(
                "Could not load backups",
                AvailableBackupsMessage,
                ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRestoreSelectedBackup))]
    private async Task RestoreSelectedBackupAsync(CancellationToken cancellationToken)
    {
        if (SelectedBackup is null)
        {
            return;
        }

        await RestoreBackupAsync(SelectedBackup.FilePath, cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanRunBackupOperation))]
    private async Task BrowseForBackupAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        try
        {
            var file = await _fileOpenService.SelectBackupAsync(cancellationToken);
            if (file is not null)
            {
                var selected = AvailableBackups.FirstOrDefault(backup =>
                    StringComparer.OrdinalIgnoreCase.Equals(backup.FilePath, file.FilePath));
                if (selected is null)
                {
                    selected = new BackupFileViewModel(file);
                    AvailableBackups.Add(selected);
                }
                SelectedBackup = selected;
                await RestoreBackupAsync(file.FilePath, cancellationToken);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            await _dialogService.ShowErrorAsync("Could not open backup", "The backup file could not be selected.", ex);
        }
        finally { IsBusy = false; }
    }

    private async Task RestoreBackupAsync(string selectedBackupPath, CancellationToken cancellationToken)
    {
        IsBusy = true;
        try
        {
            RefreshLocations();
            var confirmed = await _dialogService.ConfirmAsync(
                "Restore selected backup",
                "The current database will be replaced.\n\n"
                + $"Selected backup:\n{selectedBackupPath}\n\n"
                + "A safety backup of the current database will be created before restore.\n\n"
                + $"Safety backup folder:\n{BackupDestinationLocation}\n\n"
                + "Database work will be blocked during restore. After replacement you must close and reopen the app before continuing. Unsaved edits will be discarded.",
                "Restore selected backup");
            if (!confirmed) return;
            cancellationToken.ThrowIfCancellationRequested();
            LastRestoreResultMessage = "Restoring selected backup";

            var result = await _restoreService.RestoreAsync(selectedBackupPath, cancellationToken);
            LastRestoreResultMessage = FormatRestoreResultMessage(result);
            SafetyBackupLocation = result.SafetyBackupPath ?? "No safety backup was created.";

            if (!result.Success)
            {
                await _dialogService.ShowErrorAsync("Restore failed", LastRestoreResultMessage);
            }
        }
        catch (OperationCanceledException)
        {
            LastRestoreResultMessage = "Restore canceled. Current database was left unchanged.";
            SafetyBackupLocation = _databaseState.SafetyBackupPath ?? "No safety backup was created.";
        }
        catch (Exception ex)
        {
            LastRestoreResultMessage = _databaseState.RestartRequired
                ? "Restore needs recovery. Close the application before using the database again."
                : "Restore could not complete before replacement.";
            SafetyBackupLocation = _databaseState.SafetyBackupPath ?? "No safety backup was created.";
            await _dialogService.ShowErrorAsync("Restore failed", LastRestoreResultMessage, ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void CancelRestore()
    {
        RestoreSelectedBackupCommand.Cancel();
        BrowseForBackupCommand.Cancel();
    }

    private bool CanBackUpToOneDrive()
    {
        return CanRunBackupOperation();
    }

    private bool CanRunBackupOperation()
    {
        return !IsBusy && !_databaseState.IsRestoring && !_databaseState.RestartRequired;
    }

    private bool CanRestoreSelectedBackup()
    {
        return CanRunBackupOperation() && SelectedBackup is not null;
    }

    private void RefreshLocations()
    {
        var locations = _locationProvider.GetLocations();

        DatabaseLocation = locations.DatabasePath;
        BackupDestinationLocation = string.IsNullOrWhiteSpace(locations.BackupDestinationPath)
            ? "Backup destination unavailable"
            : locations.BackupDestinationPath;
        BackupDestinationDescription = locations.BackupDestinationDescription;
        BackupButtonText = locations.BackupDestinationDescription.Contains("OneDrive", StringComparison.OrdinalIgnoreCase)
            ? "Back up to OneDrive"
            : "Back up database";
    }

    private async Task LoadAvailableBackupsAsync(CancellationToken cancellationToken)
    {
        var previousSelectedPath = SelectedBackup?.FilePath;
        var backups = await _restoreService.GetAvailableBackupsAsync(cancellationToken);

        AvailableBackups.Clear();

        foreach (var backup in backups)
        {
            AvailableBackups.Add(new BackupFileViewModel(backup));
        }

        SelectedBackup = AvailableBackups.FirstOrDefault(backup =>
                StringComparer.OrdinalIgnoreCase.Equals(backup.FilePath, previousSelectedPath))
            ?? AvailableBackups.FirstOrDefault();

        AvailableBackupsMessage = AvailableBackups.Count == 0
            ? "No .db backup files were found in the backup destination."
            : $"{AvailableBackups.Count} backup file(s) found.";
    }

    private static string FormatRestoreResultMessage(DatabaseRestoreResult result)
    {
        if (result.Success)
        {
            return $"Restored from {result.RestoredFromPath}. "
                + $"Safety backup created at {result.SafetyBackupPath}. "
                + "Restart required. Close and reopen Model Kit Manager before continuing.";
        }

        var safetyBackupText = string.IsNullOrWhiteSpace(result.SafetyBackupPath)
            ? "No safety backup was created."
            : $"Safety backup created at {result.SafetyBackupPath}.";

        var databaseText = result.CurrentDatabaseUnchanged
            ? "Current database was left unchanged."
            : "Database replacement could not be verified. Close the app before recovery.";
        return $"Restore failed: {result.ErrorMessage} {databaseText} {safetyBackupText}";
    }

    partial void OnSelectedBackupChanged(BackupFileViewModel? value)
    {
        SelectedBackupFilePath = value?.FilePath ?? "No backup selected.";
        RestoreSelectedBackupCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsBusyChanged(bool value)
    {
        BackUpToOneDriveCommand.NotifyCanExecuteChanged();
        RefreshBackupsCommand.NotifyCanExecuteChanged();
        RestoreSelectedBackupCommand.NotifyCanExecuteChanged();
        BrowseForBackupCommand.NotifyCanExecuteChanged();
    }
}

public sealed class BackupFileViewModel
{
    private readonly DatabaseBackupInfo _backupInfo;

    public BackupFileViewModel(DatabaseBackupInfo backupInfo)
    {
        _backupInfo = backupInfo;
    }

    public string FilePath => _backupInfo.FilePath;

    public string FileName => _backupInfo.FileName;

    public string CreatedAtText => FormatDateTime(_backupInfo.CreatedAt);

    public string ModifiedAtText => FormatDateTime(_backupInfo.ModifiedAt);

    public string SizeText => FormatSize(_backupInfo.SizeBytes);

    private static string FormatDateTime(DateTimeOffset value)
    {
        return value.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
    }

    private static string FormatSize(long sizeBytes)
    {
        if (sizeBytes < 1024)
        {
            return $"{sizeBytes.ToString(CultureInfo.CurrentCulture)} B";
        }

        var sizeKilobytes = sizeBytes / 1024d;
        if (sizeKilobytes < 1024)
        {
            return $"{sizeKilobytes.ToString("0.#", CultureInfo.CurrentCulture)} KB";
        }

        var sizeMegabytes = sizeKilobytes / 1024d;
        return $"{sizeMegabytes.ToString("0.##", CultureInfo.CurrentCulture)} MB";
    }
}
