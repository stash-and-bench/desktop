using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class ConsumableListItemViewModel : ObservableObject
{
    private const string EmptyValue = "-";

    public ConsumableListItemViewModel(ConsumableListItemDto consumable)
    {
        Id = consumable.Id;
        Name = consumable.Name;
        Category = consumable.Category;
        Manufacturer = ToDisplayValue(consumable.Manufacturer);
        ProductCode = ToDisplayValue(consumable.ProductCode);
        TrackingMode = consumable.TrackingMode.ToDisplayName();
        TrackingModeValue = consumable.TrackingMode;
        CurrentStock = FormatCurrentStock(consumable);
        MinimumQuantity = FormatQuantity(
            consumable.MinimumQuantity,
            consumable.QuantityUnit);
        TargetQuantity = FormatQuantity(
            consumable.TargetQuantity,
            consumable.QuantityUnit);
        StockState = consumable.StockState.ToDisplayName();
        StockStateValue = consumable.StockState;
        StorageLocation = ToDisplayValue(consumable.StorageLocation);
        ExpirationDate = FormatDate(consumable.ExpirationDate);
        ExpirationState = consumable.ExpirationState.ToDisplayName();
        Seller = ToDisplayValue(consumable.Seller);
        ProductUrl = ToDisplayValue(consumable.ProductUrl);
        HasPhoto = consumable.HasPhoto;
    }

    public int Id { get; }

    public string Name { get; }

    public string Category { get; }

    public string Manufacturer { get; }

    public string ProductCode { get; }

    public string TrackingMode { get; }

    public ConsumableTrackingMode TrackingModeValue { get; }

    public string CurrentStock { get; }

    public string MinimumQuantity { get; }

    public string TargetQuantity { get; }

    public string StockState { get; }

    public ConsumableStockState StockStateValue { get; }

    public string StorageLocation { get; }

    public string ExpirationDate { get; }

    public string ExpirationState { get; }

    public string Seller { get; }

    public string ProductUrl { get; }

    public bool HasPhoto { get; }

    [ObservableProperty]
    private IImage? thumbnail;

    public bool HasThumbnail => Thumbnail is not null;

    public bool HasNoThumbnail => Thumbnail is null;

    internal bool ThumbnailLeaseHeld { get; set; }

    partial void OnThumbnailChanged(IImage? value)
    {
        OnPropertyChanged(nameof(HasThumbnail));
        OnPropertyChanged(nameof(HasNoThumbnail));
    }

    private static string FormatCurrentStock(ConsumableListItemDto consumable)
    {
        return consumable.TrackingMode switch
        {
            ConsumableTrackingMode.ExactQuantity => FormatQuantity(
                consumable.CurrentQuantity,
                consumable.QuantityUnit),
            ConsumableTrackingMode.ApproximateLevel =>
                consumable.ApproximateLevel?.ToDisplayName() ?? "Unknown",
            _ => "Not tracked"
        };
    }

    internal static string FormatQuantity(
        decimal? quantity,
        ConsumableQuantityUnit? unit)
    {
        if (!quantity.HasValue)
        {
            return EmptyValue;
        }

        var amount = quantity.Value.ToString("0.############################", CultureInfo.CurrentCulture);
        return unit.HasValue ? $"{amount} {unit.Value.ToDisplayName()}" : amount;
    }

    internal static string FormatDate(DateOnly? date) =>
        date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? EmptyValue;

    internal static string ToDisplayValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyValue : value;
}

public sealed record ConsumableTrackingModeOption(
    string DisplayName,
    ConsumableTrackingMode TrackingMode);

public sealed record ConsumableStockStateOption(
    string DisplayName,
    ConsumableStockState StockState);

public sealed record ConsumableExpirationStateOption(
    string DisplayName,
    ConsumableExpirationState ExpirationState);

public sealed record ConsumableSortOption(
    string DisplayName,
    ConsumableSortField Field);

public sealed record ConsumableQuantityUnitOption(
    string DisplayName,
    ConsumableQuantityUnit QuantityUnit);

public sealed record ConsumableApproximateLevelOption(
    string DisplayName,
    ConsumableApproximateLevel ApproximateLevel);
