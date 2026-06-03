namespace ModelKitManager.Application.Export;

internal static class ModelKitExportColumns
{
    public const int Name = 1;
    public const int Manufacturer = 2;
    public const int ManufacturerCode = 3;
    public const int Scale = 4;
    public const int KitKind = 5;
    public const int Status = 6;
    public const int BoughtDate = 7;
    public const int Seller = 8;
    public const int OriginalCostAmount = 9;
    public const int OriginalCostCurrency = 10;
    public const int CostUsd = 11;
    public const int CostEur = 12;
    public const int CostLocal = 13;
    public const int ExchangeRateUpdatedAt = 14;
    public const int ExternalUrl = 15;
    public const int Notes = 16;

    public static string[] CreateHeaders(string localCurrencyCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localCurrencyCode);

        return
        [
            "Name",
            "Manufacturer",
            "Manufacturer Code",
            "Scale",
            "Kit Type / Kind",
            "Status",
            "Bought Date",
            "Seller",
            "Original Cost Amount",
            "Original Cost Currency",
            "Cost USD",
            "Cost EUR",
            $"Cost {localCurrencyCode}",
            "Exchange Rate Updated At",
            "External Link",
            "Notes"
        ];
    }
}
