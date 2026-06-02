using System.Collections.ObjectModel;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class KitsPageViewModel : PageViewModelBase
{
    public KitsPageViewModel()
        : base("Kits", "Collection overview")
    {
    }

    public ObservableCollection<KitListItemViewModel> Kits { get; } = new();

    public string SummaryText => "0 kits tracked";
}
