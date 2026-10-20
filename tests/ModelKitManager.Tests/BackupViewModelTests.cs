using ModelKitManager.Application.Backup;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Tests;

public sealed class BackupViewModelTests
{
    [Fact]
    public async Task Browse_CanceledPicker_DoesNotConfirmOrRestore()
    {
        var services = new FakeBackupServices { PickedFile = null };
        var viewModel = Create(services);
        await viewModel.BrowseForBackupCommand.ExecuteAsync(null);
        Assert.Equal(0, services.ConfirmCalls);
        Assert.Equal(0, services.RestoreCalls);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task Browse_ExternalFile_UsesSameConfirmationAndShowsSafetyBackup()
    {
        var services = new FakeBackupServices();
        var viewModel = Create(services);
        await viewModel.BrowseForBackupCommand.ExecuteAsync(null);
        Assert.Equal(services.PickedFile!.FilePath, services.RestoredPath);
        Assert.Contains(services.PickedFile.FilePath, services.ConfirmationMessage);
        Assert.Contains("must close and reopen", services.ConfirmationMessage);
        Assert.Equal(services.PickedFile.FilePath, viewModel.SelectedBackupFilePath);
        Assert.Equal(services.SafetyBackupPath, viewModel.SafetyBackupLocation);
        Assert.Contains("Restart required", viewModel.LastRestoreResultMessage);
        Assert.False(viewModel.BackUpToOneDriveCommand.CanExecute(null));
        Assert.False(viewModel.RestoreSelectedBackupCommand.CanExecute(null));
        Assert.False(viewModel.BrowseForBackupCommand.CanExecute(null));
        Assert.Equal(0, services.DiscoveryCalls); // A post-restore refresh must not mask success.
    }

    [Fact]
    public async Task Confirmation_PendingOrDeclined_BlocksOtherCommandsAndDoesNotRestore()
    {
        var services = new FakeBackupServices();
        var confirmation = new TaskCompletionSource<bool>();
        services.ConfirmResult = confirmation.Task;
        var viewModel = Create(services);
        var browse = viewModel.BrowseForBackupCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsBusy);
        Assert.False(viewModel.BackUpToOneDriveCommand.CanExecute(null));
        Assert.False(viewModel.RefreshBackupsCommand.CanExecute(null));
        Assert.False(viewModel.RestoreSelectedBackupCommand.CanExecute(null));
        confirmation.SetResult(false);
        await browse;
        Assert.False(viewModel.IsBusy);
        Assert.Equal(0, services.RestoreCalls);
        Assert.True(viewModel.RestoreSelectedBackupCommand.CanExecute(null));
    }

    [Fact]
    public async Task ReplacementUncertain_DoesNotClaimUnchangedAndShowsRecoveryPath()
    {
        var services = new FakeBackupServices
        {
            Result = DatabaseRestoreResult.Failed("Replacement outcome is uncertain.", "safety.db", currentDatabaseUnchanged: false, restartRequired: true)
        };
        var viewModel = Create(services);
        await viewModel.BrowseForBackupCommand.ExecuteAsync(null);
        Assert.DoesNotContain("left unchanged", viewModel.LastRestoreResultMessage);
        Assert.Contains("Close the app before recovery", viewModel.LastRestoreResultMessage);
        Assert.Equal("safety.db", viewModel.SafetyBackupLocation);
        Assert.Single(services.Errors);
        Assert.False(viewModel.RestoreSelectedBackupCommand.CanExecute(null));
    }

    [Fact]
    public async Task CanceledAfterSafetyBackup_ShowsRetainedBackup()
    {
        var services = new FakeBackupServices { CancelRestore = true };
        var viewModel = Create(services);
        await viewModel.BrowseForBackupCommand.ExecuteAsync(null);
        Assert.Contains("Restore canceled", viewModel.LastRestoreResultMessage);
        Assert.Equal(services.SafetyBackupPath, viewModel.SafetyBackupLocation);
        Assert.True(viewModel.RestoreSelectedBackupCommand.CanExecute(null));
        Assert.Empty(services.Errors);
    }

    private static BackupViewModel Create(FakeBackupServices services) => new(services, services, services, services, services, services);

    private sealed class FakeBackupServices : IDatabaseBackupService, IDatabaseBackupLocationProvider,
        IDatabaseRestoreService, IUserDialogService, IDatabaseRestoreFileOpenService, IDatabaseOperationState
    {
        public DatabaseBackupInfo? PickedFile { get; init; } = new() { FilePath = "outside-folder/catalog.db", FileName = "catalog.db" };
        public DatabaseRestoreResult Result { get; init; } = DatabaseRestoreResult.Succeeded("outside-folder/catalog.db", "backups/safety.db");
        public bool CancelRestore { get; init; }
        public Task<bool> ConfirmResult { get; set; } = Task.FromResult(true);
        public int ConfirmCalls { get; private set; }
        public int RestoreCalls { get; private set; }
        public int DiscoveryCalls { get; private set; }
        public string? RestoredPath { get; private set; }
        public string? ConfirmationMessage { get; private set; }
        public List<string> Errors { get; } = [];
        public bool IsRestoring => false;
        public bool RestartRequired { get; private set; }
        public string? SafetyBackupPath { get; private set; }
        public event EventHandler? Changed;

        public DatabaseBackupLocations GetLocations() => new("active.db", "backups", true, "Configured backup folder");
        public Task<DatabaseBackupResult> BackupAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<DatabaseBackupInfo?> SelectBackupAsync(CancellationToken cancellationToken) => Task.FromResult(PickedFile);
        public Task<IReadOnlyList<DatabaseBackupInfo>> GetAvailableBackupsAsync(CancellationToken cancellationToken)
        {
            DiscoveryCalls++;
            return Task.FromResult<IReadOnlyList<DatabaseBackupInfo>>([]);
        }
        public Task<DatabaseRestoreResult> RestoreAsync(string path, CancellationToken cancellationToken)
        {
            RestoreCalls++;
            RestoredPath = path;
            SafetyBackupPath = Result.SafetyBackupPath;
            RestartRequired = !CancelRestore && Result.RestartRequired;
            Changed?.Invoke(this, EventArgs.Empty);
            if (CancelRestore) throw new OperationCanceledException();
            return Task.FromResult(Result);
        }
        public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel")
        {
            ConfirmCalls++;
            ConfirmationMessage = message;
            return ConfirmResult;
        }
        public Task ShowErrorAsync(string title, string message) { Errors.Add(message); return Task.CompletedTask; }
    }
}
