using CommunityToolkit.Mvvm.Input;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class BackupViewModel : PageViewModelBase
{
    public BackupViewModel()
        : base("Backup", "Local data protection")
    {
    }

    [RelayCommand(CanExecute = nameof(CanBackUp))]
    private void BackUp()
    {
    }

    private static bool CanBackUp()
    {
        return false;
    }
}
