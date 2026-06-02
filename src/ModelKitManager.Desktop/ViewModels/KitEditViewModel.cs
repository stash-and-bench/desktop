using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class KitEditViewModel : PageViewModelBase
{
    private readonly IKitLookupService _lookups;
    private readonly IModelKitService _modelKitService;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private int? kitId;

    [ObservableProperty]
    private string name = string.Empty;

    [ObservableProperty]
    private string? manufacturerCode;

    [ObservableProperty]
    private int? selectedManufacturerId;

    [ObservableProperty]
    private int? selectedScaleId;

    [ObservableProperty]
    private int? selectedKitKindId;

    [ObservableProperty]
    private int? selectedSellerId;

    [ObservableProperty]
    private KitStatus selectedStatus = KitStatus.Wishlist;

    [ObservableProperty]
    private string? notes;

    [ObservableProperty]
    private string statusText = "Ready";

    public KitEditViewModel(
        IModelKitService modelKitService,
        IKitLookupService lookups)
        : base("Add Kit", "New kit entry")
    {
        _modelKitService = modelKitService;
        _lookups = lookups;

        foreach (var status in _lookups.ListKitStatuses())
        {
            Statuses.Add(status);
        }
    }

    public ObservableCollection<LookupItemDto> Manufacturers { get; } = new();

    public ObservableCollection<LookupItemDto> Scales { get; } = new();

    public ObservableCollection<LookupItemDto> Sellers { get; } = new();

    public ObservableCollection<LookupItemDto> KitKinds { get; } = new();

    public ObservableCollection<KitStatusLookupItemDto> Statuses { get; } = new();

    public string LookupSummary => $"{Manufacturers.Count} manufacturers, {Scales.Count} scales, {KitKinds.Count} kinds";

    [RelayCommand]
    private async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        StatusText = "Loading lookups";

        try
        {
            await ReplaceAsync(Manufacturers, _lookups.ListManufacturersAsync(cancellationToken: cancellationToken));
            await ReplaceAsync(Scales, _lookups.ListScalesAsync(cancellationToken: cancellationToken));
            await ReplaceAsync(Sellers, _lookups.ListSellersAsync(cancellationToken: cancellationToken));
            await ReplaceAsync(KitKinds, _lookups.ListKitKindsAsync(cancellationToken: cancellationToken));

            StatusText = "Ready";
            OnPropertyChanged(nameof(LookupSummary));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        StatusText = "Saving kit";

        try
        {
            var modelKit = new ModelKitSaveDto
            {
                Name = Name,
                ManufacturerId = SelectedManufacturerId.GetValueOrDefault(),
                ManufacturerCode = ManufacturerCode,
                ScaleId = SelectedScaleId.GetValueOrDefault(),
                KitKindId = SelectedKitKindId.GetValueOrDefault(),
                SellerId = SelectedSellerId,
                Status = SelectedStatus,
                Notes = Notes
            };

            var result = KitId.HasValue
                ? await _modelKitService.UpdateAsync(KitId.Value, modelKit, cancellationToken)
                : await _modelKitService.CreateAsync(modelKit, cancellationToken);

            if (result.Succeeded && result.ModelKit is not null)
            {
                KitId = result.ModelKit.Id;
                StatusText = "Saved";
                return;
            }

            StatusText = result.NotFound
                ? "Kit was not found"
                : string.Join(" ", result.Validation.Errors.Select(error => error.Message));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Reset()
    {
        KitId = null;
        Name = string.Empty;
        ManufacturerCode = null;
        SelectedManufacturerId = null;
        SelectedScaleId = null;
        SelectedKitKindId = null;
        SelectedSellerId = null;
        SelectedStatus = KitStatus.Wishlist;
        Notes = null;
        StatusText = "Ready";
    }

    private static async Task ReplaceAsync<T>(
        ObservableCollection<T> target,
        Task<IReadOnlyList<T>> sourceTask)
    {
        var source = await sourceTask;

        target.Clear();

        foreach (var item in source)
        {
            target.Add(item);
        }
    }
}
