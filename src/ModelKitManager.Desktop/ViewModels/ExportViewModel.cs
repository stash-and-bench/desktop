using CommunityToolkit.Mvvm.Input;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class ExportViewModel : PageViewModelBase
{
    public ExportViewModel()
        : base("Export", "Data export")
    {
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private void Export()
    {
    }

    private static bool CanExport()
    {
        return false;
    }
}
