using System.Collections.ObjectModel;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class LookupsPageViewModel : PageViewModelBase
{
    public LookupsPageViewModel()
        : base("Lookups", "Reference data")
    {
        LookupGroups = new ObservableCollection<LookupGroupViewModel>
        {
            new("Manufacturers", "Brands and kit makers"),
            new("Scales", "Common modeling scales"),
            new("Statuses", "Collection workflow states"),
            new("Currencies", "Purchase and valuation currencies")
        };
    }

    public ObservableCollection<LookupGroupViewModel> LookupGroups { get; }
}

public sealed class LookupGroupViewModel
{
    public LookupGroupViewModel(string name, string description)
    {
        Name = name;
        Description = description;
    }

    public string Name { get; }

    public string Description { get; }
}
