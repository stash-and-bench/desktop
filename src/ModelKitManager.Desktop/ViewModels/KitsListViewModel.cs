using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class KitsListViewModel : PageViewModelBase
{
    private readonly IModelKitService _modelKitService;

    [ObservableProperty]
    private bool includeTrashed;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string? searchText;

    [ObservableProperty]
    private string statusText = "Ready";

    public KitsListViewModel(IModelKitService modelKitService)
        : base("Kits", "Collection overview")
    {
        _modelKitService = modelKitService;
    }

    public ObservableCollection<KitListItemViewModel> Kits { get; } = new();

    public string SummaryText => $"{Kits.Count} kits tracked";

    public int TotalKits => Kits.Count;

    public int InProgressCount { get; private set; }

    public int CompletedCount { get; private set; }

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        StatusText = "Loading kits";

        try
        {
            var kits = await _modelKitService.ListAsync(
                new ModelKitListQuery
                {
                    SearchText = SearchText,
                    IncludeTrashed = IncludeTrashed,
                    SortBy = ModelKitSortField.Name
                },
                cancellationToken);

            Kits.Clear();

            foreach (var kit in kits)
            {
                Kits.Add(new KitListItemViewModel(kit));
            }

            InProgressCount = kits.Count(kit => kit.Status is KitStatus.Started or KitStatus.OnHold);
            CompletedCount = kits.Count(kit => kit.Status == KitStatus.Completed);
            StatusText = "Ready";
            OnSummaryChanged();
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnIncludeTrashedChanged(bool value)
    {
        StatusText = "Filter changed";
    }

    partial void OnSearchTextChanged(string? value)
    {
        StatusText = "Search changed";
    }

    private void OnSummaryChanged()
    {
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(TotalKits));
        OnPropertyChanged(nameof(InProgressCount));
        OnPropertyChanged(nameof(CompletedCount));
    }
}
