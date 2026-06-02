using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Application.ModelKits;

public sealed record ModelKitDetailsDto
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public int? ManufacturerId { get; init; }

    public string Manufacturer { get; init; } = string.Empty;

    public string? ManufacturerCode { get; init; }

    public int? ScaleId { get; init; }

    public string Scale { get; init; } = string.Empty;

    public int? KitKindId { get; init; }

    public string KitKind { get; init; } = string.Empty;

    public KitStatus Status { get; init; }

    public string StatusDisplayName { get; init; } = string.Empty;

    public int? SellerId { get; init; }

    public string? Seller { get; init; }

    public DateOnly? BoughtDate { get; init; }

    public decimal? OriginalCostAmount { get; init; }

    public CurrencyCode? OriginalCostCurrency { get; init; }

    public decimal? CostUsd { get; init; }

    public decimal? CostEur { get; init; }

    public decimal? CostLocal { get; init; }

    public string? LocalCurrencyCode { get; init; }

    public DateTimeOffset? ExchangeRateUpdatedAt { get; init; }

    public string? ExternalUrl { get; init; }

    public string? Notes { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }
}
