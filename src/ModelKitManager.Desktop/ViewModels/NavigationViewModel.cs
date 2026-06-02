using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class NavigationViewModel : ViewModelBase
{
    [ObservableProperty]
    private PageViewModelBase? currentPage;

    [ObservableProperty]
    private NavigationItemViewModel? selectedItem;

    public NavigationViewModel(
        KitsListViewModel kits,
        KitEditViewModel addKit,
        LookupsViewModel lookups,
        ExportViewModel export,
        BackupViewModel backup)
    {
        Items = new ObservableCollection<NavigationItemViewModel>
        {
            new("Kits", NavigationPageKey.Kits, kits),
            new("Add Kit", NavigationPageKey.AddKit, addKit),
            new("Lookups", NavigationPageKey.Lookups, lookups),
            new("Export", NavigationPageKey.Export, export),
            new("Backup", NavigationPageKey.Backup, backup)
        };

        SelectedItem = Items[0];
    }

    public ObservableCollection<NavigationItemViewModel> Items { get; }

    [RelayCommand]
    private void NavigateToKits()
    {
        NavigateTo(NavigationPageKey.Kits);
    }

    [RelayCommand]
    private void NavigateToAddKit()
    {
        NavigateTo(NavigationPageKey.AddKit);
    }

    [RelayCommand]
    private void NavigateToLookups()
    {
        NavigateTo(NavigationPageKey.Lookups);
    }

    [RelayCommand]
    private void NavigateToExport()
    {
        NavigateTo(NavigationPageKey.Export);
    }

    [RelayCommand]
    private void NavigateToBackup()
    {
        NavigateTo(NavigationPageKey.Backup);
    }

    partial void OnSelectedItemChanged(NavigationItemViewModel? value)
    {
        if (value is not null)
        {
            CurrentPage = value.Page;
        }
    }

    private void NavigateTo(NavigationPageKey pageKey)
    {
        var item = Items.FirstOrDefault(navigationItem => navigationItem.PageKey == pageKey);
        if (item is not null)
        {
            SelectedItem = item;
        }
    }
}
