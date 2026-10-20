using System.Globalization;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class KitListItemViewModel
{
    private const string EmptyValue = "-";

    public KitListItemViewModel(ModelKitListItemDto modelKit)
    {
        Id = modelKit.Id;
        Name = modelKit.Name;
        Manufacturer = ToDisplayValue(modelKit.Manufacturer);
        ManufacturerCode = modelKit.ManufacturerCode ?? string.Empty;
        Scale = ToDisplayValue(modelKit.Scale);
        KitKind = ToDisplayValue(modelKit.KitKind);
        Status = modelKit.StatusDisplayName;
        StatusValue = modelKit.Status;
        Seller = ToDisplayValue(modelKit.Seller);
        BoughtDate = modelKit.BoughtDate;
        BoughtDateText = modelKit.BoughtDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? EmptyValue;
        OriginalCostAmount = modelKit.OriginalCostAmount;
        OriginalCostCurrency = modelKit.OriginalCostCurrency;
        OriginalCostText = FormatOriginalCost(modelKit.OriginalCostAmount, modelKit.OriginalCostCurrency);
        CostUsdText = FormatAmount(modelKit.CostUsd);
        CostEurText = FormatAmount(modelKit.CostEur);
        CostLocalText = modelKit.CostLocal.HasValue
            ? $"{FormatAmount(modelKit.CostLocal)} {(!string.IsNullOrWhiteSpace(modelKit.LocalCurrencyCode) ? modelKit.LocalCurrencyCode : "(currency unspecified)")}"
            : EmptyValue;
        ExternalUrl = modelKit.ExternalUrl;
        HasExternalUrl = !string.IsNullOrWhiteSpace(modelKit.ExternalUrl);
        ExternalLinkText = HasExternalUrl ? "Open" : EmptyValue;
    }

    public int Id { get; }

    public string Name { get; }

    public string Manufacturer { get; }

    public string ManufacturerCode { get; }

    public string Scale { get; }

    public string KitKind { get; }

    public string Status { get; }

    public KitStatus StatusValue { get; }

    public bool IsTrashed => StatusValue == KitStatus.Trashed;

    public bool CanMoveToTrash => !IsTrashed;

    public string Seller { get; }

    public DateOnly? BoughtDate { get; }

    public string BoughtDateText { get; }

    public decimal? OriginalCostAmount { get; }

    public CurrencyCode? OriginalCostCurrency { get; }

    public string OriginalCostText { get; }

    public string CostUsdText { get; }

    public string CostEurText { get; }

    public string CostLocalText { get; }

    public string? ExternalUrl { get; }

    public bool HasExternalUrl { get; }

    public string ExternalLinkText { get; }

    private static string ToDisplayValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? EmptyValue : value;
    }

    private static string FormatOriginalCost(decimal? amount, CurrencyCode? currency)
    {
        if (!amount.HasValue)
        {
            return EmptyValue;
        }

        var formattedAmount = FormatAmount(amount);

        return currency.HasValue
            ? $"{formattedAmount} {currency.Value}"
            : formattedAmount;
    }

    private static string FormatAmount(decimal? amount)
    {
        return amount.HasValue
            ? amount.Value.ToString("0.00", CultureInfo.CurrentCulture)
            : EmptyValue;
    }
}
