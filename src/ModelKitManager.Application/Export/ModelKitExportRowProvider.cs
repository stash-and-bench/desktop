using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Extensions;

namespace ModelKitManager.Application.Export;

internal sealed class ModelKitExportRowProvider : IModelKitExportRowProvider
{
    private readonly IModelKitStore _modelKits;

    public ModelKitExportRowProvider(IModelKitStore modelKits)
    {
        _modelKits = modelKits;
    }

    public async Task<IReadOnlyList<ModelKitExportRow>> ListAsync(CancellationToken cancellationToken)
    {
        var kits = await _modelKits.ListAsync(cancellationToken);

        return kits
            .OrderBy(modelKit => modelKit.Name)
            .ThenBy(modelKit => modelKit.Id)
            .Select(modelKit => new ModelKitExportRow
            {
                Name = modelKit.Name,
                Manufacturer = ToNullIfWhiteSpace(modelKit.Manufacturer?.Name),
                ManufacturerCode = modelKit.ManufacturerCode,
                Scale = ToNullIfWhiteSpace(modelKit.Scale?.Name),
                KitKind = ToNullIfWhiteSpace(modelKit.KitKind?.Name),
                Status = modelKit.Status.ToDisplayName(),
                BoughtDate = modelKit.BoughtDate,
                Seller = ToNullIfWhiteSpace(modelKit.Seller?.Name),
                OriginalCostAmount = modelKit.OriginalCostAmount,
                OriginalCostCurrency = modelKit.OriginalCostCurrency?.Value,
                CostUsd = modelKit.CostUsd,
                CostEur = modelKit.CostEur,
                CostLocal = modelKit.CostLocal,
                LocalCurrencyCode = modelKit.LocalCurrencyCode,
                ExchangeRateUpdatedAt = modelKit.ExchangeRateUpdatedAt,
                ExternalUrl = modelKit.ExternalUrl,
                Notes = modelKit.Notes
            })
            .ToArray();
    }

    private static string? ToNullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
