namespace ModelKitManager.Application.Export;

public sealed class ModelKitExportRow
{
    public string Name { get; set; } = string.Empty;

    public string? Manufacturer { get; set; }

    public string? ManufacturerCode { get; set; }

    public string? Scale { get; set; }

    public string? KitKind { get; set; }

    public string Status { get; set; } = string.Empty;

    public DateOnly? BoughtDate { get; set; }

    public string? Seller { get; set; }

    public decimal? OriginalCostAmount { get; set; }

    public string? OriginalCostCurrency { get; set; }

    public decimal? CostUsd { get; set; }

    public decimal? CostEur { get; set; }

    public decimal? CostLocal { get; set; }

    public string? LocalCurrencyCode { get; set; }

    public DateTimeOffset? ExchangeRateUpdatedAt { get; set; }

    public string? ExternalUrl { get; set; }

    public string? Notes { get; set; }
}
