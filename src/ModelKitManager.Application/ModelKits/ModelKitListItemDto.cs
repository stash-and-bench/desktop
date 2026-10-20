using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Application.ModelKits;

public sealed record ModelKitListItemDto
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? Manufacturer { get; init; } = string.Empty;

    public string? ManufacturerCode { get; init; }

    public string? Scale { get; init; } = string.Empty;

    public string? KitKind { get; init; } = string.Empty;

    public KitStatus Status { get; init; }

    public string StatusDisplayName { get; init; } = string.Empty;

    public string? Seller { get; init; }

    public DateOnly? BoughtDate { get; init; }

    public decimal? OriginalCostAmount { get; init; }

    public CurrencyCode? OriginalCostCurrency { get; init; }

    public decimal? CostUsd { get; init; }

    public decimal? CostEur { get; init; }

    public decimal? CostLocal { get; init; }

    public string? LocalCurrencyCode { get; init; }

    public string? ExternalUrl { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }
}
