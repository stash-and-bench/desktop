using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class ConsumableDetailsSummaryViewModel
    : ObservableObject,
      IDisposable
{
    private readonly CurrencyOptions _currencyOptions;

    public ConsumableDetailsSummaryViewModel(
        ConsumableDetailsDto consumable,
        CurrencyOptions currencyOptions,
        IImage? photo = null,
        bool photoUnavailable = false)
    {
        _currencyOptions = currencyOptions;
        CurrencyOptionsValidator.ValidateAndNormalize(currencyOptions);

        Id = consumable.Id;
        Name = consumable.Name;
        Category = consumable.Category;
        Manufacturer =
            ConsumableListItemViewModel.ToDisplayValue(consumable.Manufacturer);
        ProductCode =
            ConsumableListItemViewModel.ToDisplayValue(consumable.ProductCode);
        Description =
            ConsumableListItemViewModel.ToDisplayValue(consumable.Description);
        StorageLocation =
            ConsumableListItemViewModel.ToDisplayValue(consumable.StorageLocation);
        Notes = consumable.Notes;
        TrackingModeValue = consumable.TrackingMode;
        TrackingMode = consumable.TrackingMode.ToDisplayName();
        CurrentStock = consumable.TrackingMode switch
        {
            ConsumableTrackingMode.ExactQuantity =>
                ConsumableListItemViewModel.FormatQuantity(
                    consumable.CurrentQuantity,
                    consumable.QuantityUnit),
            ConsumableTrackingMode.ApproximateLevel =>
                consumable.ApproximateLevel?.ToDisplayName() ?? "Unknown",
            _ => "Not tracked"
        };
        CurrentQuantity = consumable.CurrentQuantity;
        QuantityUnit = consumable.QuantityUnit?.ToDisplayName() ?? "-";
        ApproximateLevel = consumable.ApproximateLevel;
        ApproximateLevelText =
            consumable.ApproximateLevel?.ToDisplayName() ?? "-";
        MinimumQuantity = ConsumableListItemViewModel.FormatQuantity(
            consumable.MinimumQuantity,
            consumable.QuantityUnit);
        TargetQuantity = ConsumableListItemViewModel.FormatQuantity(
            consumable.TargetQuantity,
            consumable.QuantityUnit);
        PackageSize = ConsumableListItemViewModel.FormatQuantity(
            consumable.PackageSize,
            consumable.QuantityUnit);
        StockState = consumable.StockState.ToDisplayName();
        Seller = ConsumableListItemViewModel.ToDisplayValue(consumable.Seller);
        PurchaseDate =
            ConsumableListItemViewModel.FormatDate(consumable.PurchaseDate);
        OriginalCost = FormatOriginalCost(
            consumable.OriginalCostAmount,
            consumable.OriginalCostCurrency);
        CostUsd = FormatAmount(consumable.CostUsd);
        CostEur = FormatAmount(consumable.CostEur);
        CostLocal = FormatAmount(consumable.CostLocal);
        LocalCurrencyLabel = string.IsNullOrWhiteSpace(consumable.LocalCurrencyCode)
            ? "Currency unspecified" : consumable.LocalCurrencyCode;
        ProductUrl = consumable.ProductUrl;
        HasProductUrl = !string.IsNullOrWhiteSpace(consumable.ProductUrl);
        OpenedDate = ConsumableListItemViewModel.FormatDate(consumable.OpenedDate);
        ExpirationDate =
            ConsumableListItemViewModel.FormatDate(consumable.ExpirationDate);
        ExpirationState = consumable.ExpirationState.ToDisplayName();
        UpdatedAt = consumable.UpdatedAt.ToString("g", CultureInfo.CurrentCulture);
        Photo = photo;
        HasPhoto = photo is not null;
        HasNoPhoto = photo is null;
        PhotoStatusText = photoUnavailable
            ? "The stored photo could not be displayed."
            : "No photo.";
    }

    public int Id { get; }

    public string Name { get; }

    public string Category { get; }

    public string Manufacturer { get; }

    public string ProductCode { get; }

    public string Description { get; }

    public string StorageLocation { get; }

    public string? Notes { get; }

    public ConsumableTrackingMode TrackingModeValue { get; }

    public string TrackingMode { get; }

    public string CurrentStock { get; }

    public decimal? CurrentQuantity { get; }

    public string QuantityUnit { get; }

    public ConsumableApproximateLevel? ApproximateLevel { get; }

    public string ApproximateLevelText { get; }

    public string MinimumQuantity { get; }

    public string TargetQuantity { get; }

    public string PackageSize { get; }

    public string StockState { get; }

    public string Seller { get; }

    public string PurchaseDate { get; }

    public string OriginalCost { get; }

    public string CostUsd { get; }

    public string CostEur { get; }

    public string CostLocal { get; }

    public string LocalCurrencyLabel { get; }

    public string? ProductUrl { get; }

    public bool HasProductUrl { get; }

    public string OpenedDate { get; }

    public string ExpirationDate { get; }

    public string ExpirationState { get; }

    public string UpdatedAt { get; }

    public IImage? Photo { get; }

    public bool HasPhoto { get; }

    public bool HasNoPhoto { get; }

    public string PhotoStatusText { get; }

    public bool IsExactQuantity =>
        TrackingModeValue == ConsumableTrackingMode.ExactQuantity;

    public bool IsApproximateLevel =>
        TrackingModeValue == ConsumableTrackingMode.ApproximateLevel;

    public bool IsNotTracked =>
        TrackingModeValue == ConsumableTrackingMode.NotTracked;

    public void NotifyLocalCurrencyChanged()
    {
        OnPropertyChanged(nameof(LocalCurrencyLabel));
    }

    public void Dispose()
    {
        (Photo as IDisposable)?.Dispose();
    }

    private static string FormatOriginalCost(
        decimal? amount,
        CurrencyCode? currency)
    {
        if (!amount.HasValue)
        {
            return "-";
        }

        var formatted = FormatAmount(amount);
        return currency.HasValue ? $"{formatted} {currency.Value}" : formatted;
    }

    private static string FormatAmount(decimal? amount) =>
        amount?.ToString("0.00", CultureInfo.CurrentCulture) ?? "-";
}
