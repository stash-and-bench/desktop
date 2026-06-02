using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Lookups;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class LookupsViewModel : PageViewModelBase
{
    private readonly IKitLookupService _lookups;

    [ObservableProperty]
    private bool isBusy;

    public LookupsViewModel(IKitLookupService lookups)
        : base("Lookups", "Reference data")
    {
        _lookups = lookups;

        LookupGroups = new ObservableCollection<LookupGroupViewModel>
        {
            new("Manufacturers", "Brands and kit makers"),
            new("Scales", "Common modeling scales"),
            new("Sellers", "Shops, marketplaces, and private sellers"),
            new("Kit kinds", "Kit categories such as aircraft, armor, and figures"),
            new("Statuses", "Collection workflow states", _lookups.ListKitStatuses().Count)
        };
    }

    public ObservableCollection<LookupGroupViewModel> LookupGroups { get; }

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;

        try
        {
            LookupGroups[0].EntryCount = (await _lookups.ListManufacturersAsync(false, cancellationToken)).Count;
            LookupGroups[1].EntryCount = (await _lookups.ListScalesAsync(false, cancellationToken)).Count;
            LookupGroups[2].EntryCount = (await _lookups.ListSellersAsync(false, cancellationToken)).Count;
            LookupGroups[3].EntryCount = (await _lookups.ListKitKindsAsync(false, cancellationToken)).Count;
            LookupGroups[4].EntryCount = _lookups.ListKitStatuses().Count;
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed partial class LookupGroupViewModel : ViewModelBase
{
    [ObservableProperty]
    private int entryCount;

    public LookupGroupViewModel(
        string name,
        string description,
        int entryCount = 0)
    {
        Name = name;
        Description = description;
        EntryCount = entryCount;
    }

    public string Name { get; }

    public string Description { get; }

    public string EntryCountText => $"{EntryCount} entries";

    partial void OnEntryCountChanged(int value)
    {
        OnPropertyChanged(nameof(EntryCountText));
    }
}
