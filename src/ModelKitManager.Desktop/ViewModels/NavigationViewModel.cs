using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class NavigationViewModel : ViewModelBase
{
    private readonly KitEditViewModel _addKit;
    private readonly KitsListViewModel _kits;
    private bool _keepEditorStateOnNextSelection;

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
        _kits = kits;
        _addKit = addKit;

        _kits.NewKitRequested += OnNewKitRequested;
        _kits.EditKitRequested += OnEditKitRequested;
        _addKit.Saved += OnKitSaved;
        _addKit.CancelRequested += OnEditCanceled;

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
        _ = _addKit.StartNewAsync();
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
            OnPageSelected(value.Page);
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

    private void OnPageSelected(PageViewModelBase page)
    {
        switch (page)
        {
            case KitsListViewModel:
                _ = _kits.InitializeAsync();
                break;
            case LookupsViewModel lookups:
                _ = lookups.InitializeAsync();
                break;
            case BackupViewModel backup:
                _ = backup.InitializeAsync();
                break;
            case KitEditViewModel when _keepEditorStateOnNextSelection:
                _keepEditorStateOnNextSelection = false;
                break;
            case KitEditViewModel:
                _ = _addKit.StartNewAsync();
                break;
        }
    }

    private async void OnNewKitRequested(object? sender, EventArgs e)
    {
        _keepEditorStateOnNextSelection = true;
        await _addKit.StartNewAsync();
        NavigateTo(NavigationPageKey.AddKit);
    }

    private async void OnEditKitRequested(object? sender, int kitId)
    {
        _keepEditorStateOnNextSelection = true;
        await _addKit.LoadForEditAsync(kitId);
        NavigateTo(NavigationPageKey.AddKit);
    }

    private async void OnKitSaved(object? sender, int kitId)
    {
        NavigateTo(NavigationPageKey.Kits);
        await _kits.ReloadAsync();
    }

    private void OnEditCanceled(object? sender, EventArgs e)
    {
        NavigateTo(NavigationPageKey.Kits);
    }
}
