using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    private PageViewModelBase? currentPage;

    [ObservableProperty]
    private NavigationItemViewModel? selectedNavigationItem;

    public MainViewModel(
        KitsPageViewModel kitsPage,
        AddKitPageViewModel addKitPage,
        LookupsPageViewModel lookupsPage,
        ExportPageViewModel exportPage,
        BackupPageViewModel backupPage,
        ModelKitDatabaseOptions databaseOptions)
    {
        DatabasePath = databaseOptions.DatabasePath;

        NavigationItems = new ObservableCollection<NavigationItemViewModel>
        {
            new("Kits", kitsPage),
            new("Add Kit", addKitPage),
            new("Lookups", lookupsPage),
            new("Export", exportPage),
            new("Backup", backupPage)
        };

        SelectedNavigationItem = NavigationItems[0];
    }

    public string ApplicationTitle => "Model Kit Manager";

    public string DatabasePath { get; }

    public ObservableCollection<NavigationItemViewModel> NavigationItems { get; }

    partial void OnSelectedNavigationItemChanged(NavigationItemViewModel? value)
    {
        if (value is not null)
        {
            CurrentPage = value.Page;
        }
    }
}
