using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.UI;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class NavigationViewModel : ViewModelBase
{
    private readonly KitEditViewModel _addKit;
    private readonly IUserDialogService _dialogs;
    private readonly KitsListViewModel _kits;
    private readonly SummaryViewModel _summary;
    private bool _keepEditorStateOnNextSelection;
    private bool _isUpdatingSelection;

    [ObservableProperty]
    private PageViewModelBase? currentPage;

    [ObservableProperty]
    private NavigationItemViewModel? selectedItem;

    [ObservableProperty]
    private NavigationItemViewModel? selectedPrimaryItem;

    [ObservableProperty]
    private NavigationItemViewModel? selectedToolItem;

    public NavigationViewModel(
        KitsListViewModel kits,
        SummaryViewModel summary,
        KitEditViewModel addKit,
        LookupsViewModel lookups,
        ImportViewModel import,
        ExportViewModel export,
        BackupViewModel backup,
        SettingsViewModel settings,
        IUserDialogService dialogs)
    {
        _kits = kits;
        _summary = summary;
        _addKit = addKit;
        _dialogs = dialogs;

        _kits.NewKitRequested += OnNewKitRequested;
        _kits.EditKitRequested += OnEditKitRequested;
        _addKit.Saved += OnKitSaved;
        _addKit.CancelRequested += OnEditCanceled;
        import.ImportCompleted += OnImportCompleted;

        PrimaryItems = new ObservableCollection<NavigationItemViewModel>
        {
            new("Kits", FluentIconData.Kits, NavigationPageKey.Kits, kits),
            new("Summary", FluentIconData.Summary, NavigationPageKey.Summary, summary),
            new("Add Kit", FluentIconData.Add, NavigationPageKey.AddKit, addKit),
            new("Lookups", FluentIconData.Lookups, NavigationPageKey.Lookups, lookups)
        };

        ToolItems = new ObservableCollection<NavigationItemViewModel>
        {
            new("Import", FluentIconData.Import, NavigationPageKey.Import, import),
            new("Export", FluentIconData.Export, NavigationPageKey.Export, export),
            new("Backup", FluentIconData.Backup, NavigationPageKey.Backup, backup),
            new("Settings", FluentIconData.Settings, NavigationPageKey.Settings, settings)
        };

        SelectedPrimaryItem = PrimaryItems[0];
    }

    public ObservableCollection<NavigationItemViewModel> PrimaryItems { get; }

    public ObservableCollection<NavigationItemViewModel> ToolItems { get; }

    [RelayCommand]
    private void NavigateToKits()
    {
        NavigateTo(NavigationPageKey.Kits);
    }

    [RelayCommand]
    private void NavigateToSummary()
    {
        NavigateTo(NavigationPageKey.Summary);
    }

    [RelayCommand]
    private void NavigateToAddKit()
    {
        _keepEditorStateOnNextSelection = true;
        RunNavigationTask(() => _addKit.StartNewAsync(), "Could not open kit editor");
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
    private void NavigateToImport()
    {
        NavigateTo(NavigationPageKey.Import);
    }

    [RelayCommand]
    private void NavigateToBackup()
    {
        NavigateTo(NavigationPageKey.Backup);
    }

    [RelayCommand]
    private void NavigateToSettings()
    {
        NavigateTo(NavigationPageKey.Settings);
    }

    partial void OnSelectedPrimaryItemChanged(NavigationItemViewModel? value)
    {
        if (value is not null && !_isUpdatingSelection)
        {
            SelectItem(value, clearPrimarySelection: false, clearToolSelection: true);
        }
    }

    partial void OnSelectedToolItemChanged(NavigationItemViewModel? value)
    {
        if (value is not null && !_isUpdatingSelection)
        {
            SelectItem(value, clearPrimarySelection: true, clearToolSelection: false);
        }
    }

    private void NavigateTo(NavigationPageKey pageKey)
    {
        var primaryItem = PrimaryItems.FirstOrDefault(navigationItem => navigationItem.PageKey == pageKey);
        if (primaryItem is not null)
        {
            SelectItem(primaryItem, clearPrimarySelection: false, clearToolSelection: true);
            return;
        }

        var toolItem = ToolItems.FirstOrDefault(navigationItem => navigationItem.PageKey == pageKey);
        if (toolItem is not null)
        {
            SelectItem(toolItem, clearPrimarySelection: true, clearToolSelection: false);
        }
    }

    private void SelectItem(
        NavigationItemViewModel item,
        bool clearPrimarySelection,
        bool clearToolSelection)
    {
        _isUpdatingSelection = true;
        try
        {
            if (clearPrimarySelection)
            {
                SelectedPrimaryItem = null;
            }
            else
            {
                SelectedPrimaryItem = item;
            }

            if (clearToolSelection)
            {
                SelectedToolItem = null;
            }
            else
            {
                SelectedToolItem = item;
            }

            SelectedItem = item;
        }
        finally
        {
            _isUpdatingSelection = false;
        }

        CurrentPage = item.Page;
        OnPageSelected(item.Page);
    }

    private void OnPageSelected(PageViewModelBase page)
    {
        switch (page)
        {
            case KitsListViewModel:
                RunNavigationTask(() => _kits.InitializeAsync(), "Could not load kits");
                break;
            case SummaryViewModel:
                RunNavigationTask(() => _summary.InitializeAsync(), "Could not load summary");
                break;
            case LookupsViewModel lookups:
                RunNavigationTask(() => lookups.InitializeAsync(), "Could not load lookups");
                break;
            case BackupViewModel backup:
                RunNavigationTask(backup.InitializeAsync, "Could not load backups");
                break;
            case KitEditViewModel when _keepEditorStateOnNextSelection:
                _keepEditorStateOnNextSelection = false;
                break;
            case KitEditViewModel:
                RunNavigationTask(() => _addKit.StartNewAsync(), "Could not open kit editor");
                break;
        }
    }

    private async void OnNewKitRequested(object? sender, EventArgs e)
    {
        try
        {
            _keepEditorStateOnNextSelection = true;
            await _addKit.StartNewAsync();
            NavigateTo(NavigationPageKey.AddKit);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not open kit editor", ex);
        }
    }

    private async void OnEditKitRequested(object? sender, int kitId)
    {
        try
        {
            _keepEditorStateOnNextSelection = true;
            await _addKit.LoadForEditAsync(kitId);
            NavigateTo(NavigationPageKey.AddKit);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not open kit editor", ex);
        }
    }

    private async void OnKitSaved(object? sender, int kitId)
    {
        try
        {
            NavigateTo(NavigationPageKey.Kits);
            await _kits.ReloadAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reload kits", ex);
        }
    }

    private void OnEditCanceled(object? sender, EventArgs e)
    {
        NavigateTo(NavigationPageKey.Kits);
    }

    private async void OnImportCompleted(object? sender, EventArgs e)
    {
        try
        {
            await _kits.ReloadAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reload kits after import", ex);
        }
    }

    private void RunNavigationTask(Func<Task> action, string title)
    {
        _ = RunNavigationTaskAsync(action, title);
    }

    private async Task RunNavigationTaskAsync(Func<Task> action, string title)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await ShowNavigationErrorAsync(title, ex);
        }
    }

    private Task ShowNavigationErrorAsync(string title, Exception exception)
    {
        return _dialogs.ShowErrorAsync(title, exception.Message);
    }
}
