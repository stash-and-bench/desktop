using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class NavigationViewModel : ViewModelBase
{
    private readonly KitEditViewModel _addKit;
    private readonly IUserDialogService _dialogs;
    private readonly KitsListViewModel _kits;
    private readonly SummaryViewModel _summary;
    private bool _keepEditorStateOnNextSelection;

    [ObservableProperty]
    private PageViewModelBase? currentPage;

    [ObservableProperty]
    private NavigationItemViewModel? selectedItem;

    public NavigationViewModel(
        KitsListViewModel kits,
        SummaryViewModel summary,
        KitEditViewModel addKit,
        LookupsViewModel lookups,
        ImportViewModel import,
        ExportViewModel export,
        BackupViewModel backup,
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

        Items = new ObservableCollection<NavigationItemViewModel>
        {
            new("Kits", NavigationPageKey.Kits, kits),
            new("Summary", NavigationPageKey.Summary, summary),
            new("Add Kit", NavigationPageKey.AddKit, addKit),
            new("Lookups", NavigationPageKey.Lookups, lookups),
            new("Import", NavigationPageKey.Import, import),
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
