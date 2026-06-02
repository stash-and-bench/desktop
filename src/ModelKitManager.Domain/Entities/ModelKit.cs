namespace ModelKitManager.Domain.Entities;

using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

public sealed class ModelKit
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int? ManufacturerId { get; set; }

    public Manufacturer? Manufacturer { get; set; }

    public string? ManufacturerCode { get; set; }

    public int? ScaleId { get; set; }

    public Scale? Scale { get; set; }

    public int? KitKindId { get; set; }

    public KitKind? KitKind { get; set; }

    public KitStatus Status { get; set; } = KitStatus.Wishlist;

    public int? SellerId { get; set; }

    public Seller? Seller { get; set; }

    public DateOnly? BoughtDate { get; set; }

    public decimal? OriginalCostAmount { get; set; }

    public CurrencyCode? OriginalCostCurrency { get; set; }

    public decimal? CostUsd { get; set; }

    public decimal? CostEur { get; set; }

    public decimal? CostLocal { get; set; }

    public string? LocalCurrencyCode { get; set; }

    public DateTimeOffset? ExchangeRateUpdatedAt { get; set; }

    public string? ExternalUrl { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
