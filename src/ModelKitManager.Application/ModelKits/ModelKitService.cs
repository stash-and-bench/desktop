using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Application.Results;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.Extensions;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Application.ModelKits;

public sealed class ModelKitService(
    IModelKitStore modelKits,
    ILookupStore<Manufacturer> manufacturers,
    ILookupStore<Scale> scales,
    ILookupStore<Seller> sellers,
    ILookupStore<KitKind> kitKinds,
    CurrencyOptions currencyOptions)
    : IModelKitService
{
    public async Task<IReadOnlyList<ModelKitListItemDto>> ListAsync(
        ModelKitListQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        query ??= new ModelKitListQuery();

        var kits = await modelKits.ListAsync(cancellationToken);

        var filtered = ApplyFilters(kits, query);
        var sorted = ApplySort(filtered, query);

        return sorted.Select(MapListItem).ToArray();
    }

    public async Task<ModelKitDetailsDto?> GetDetailsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var modelKit = await modelKits.GetByIdAsync(id, cancellationToken);

        return modelKit is null ? null : MapDetails(modelKit);
    }

    public async Task<SaveModelKitResult> CreateAsync(
        ModelKitSaveDto modelKit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(modelKit);

        var validation = await ValidateAsync(modelKit, cancellationToken);
        if (!validation.IsValid)
        {
            return SaveModelKitResult.Invalid(validation);
        }

        var saved = await modelKits.AddAsync(CreateEntity(modelKit), cancellationToken);

        return SaveModelKitResult.Success(MapDetails(saved));
    }

    public async Task<SaveModelKitResult> UpdateAsync(
        int id,
        ModelKitSaveDto modelKit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(modelKit);

        if (id <= 0)
        {
            return SaveModelKitResult.Missing();
        }

        var validation = await ValidateAsync(modelKit, cancellationToken);
        if (!validation.IsValid)
        {
            return SaveModelKitResult.Invalid(validation);
        }

        var entity = CreateEntity(modelKit);
        entity.Id = id;

        var updated = await modelKits.UpdateAsync(entity, cancellationToken);
        if (!updated)
        {
            return SaveModelKitResult.Missing();
        }

        var saved = await modelKits.GetByIdAsync(id, cancellationToken);

        return saved is null
            ? SaveModelKitResult.Missing()
            : SaveModelKitResult.Success(MapDetails(saved));
    }

    public async Task<DeleteModelKitResult> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var modelKit = await modelKits.GetByIdAsync(id, cancellationToken);
        if (modelKit is null)
        {
            return DeleteModelKitResult.Missing();
        }

        modelKit.Status = KitStatus.Trashed;

        var updated = await modelKits.UpdateAsync(modelKit, cancellationToken);

        return updated ? DeleteModelKitResult.Success() : DeleteModelKitResult.Missing();
    }

    private static IEnumerable<ModelKit> ApplyFilters(
        IEnumerable<ModelKit> kits,
        ModelKitListQuery query)
    {
        var filtered = kits;

        if (!query.IncludeTrashed)
        {
            filtered = filtered.Where(modelKit => modelKit.Status != KitStatus.Trashed);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchText))
        {
            var searchText = query.SearchText.Trim();
            filtered = filtered.Where(modelKit => MatchesSearch(modelKit, searchText));
        }

        if (query.ManufacturerId.HasValue)
        {
            filtered = filtered.Where(modelKit => modelKit.ManufacturerId == query.ManufacturerId.Value);
        }

        if (query.ScaleId.HasValue)
        {
            filtered = filtered.Where(modelKit => modelKit.ScaleId == query.ScaleId.Value);
        }

        if (query.SellerId.HasValue)
        {
            filtered = filtered.Where(modelKit => modelKit.SellerId == query.SellerId.Value);
        }

        if (query.KitKindId.HasValue)
        {
            filtered = filtered.Where(modelKit => modelKit.KitKindId == query.KitKindId.Value);
        }

        if (query.Status.HasValue)
        {
            filtered = filtered.Where(modelKit => modelKit.Status == query.Status.Value);
        }

        if (query.HasExternalUrl.HasValue)
        {
            filtered = filtered.Where(modelKit =>
                !string.IsNullOrWhiteSpace(modelKit.ExternalUrl) == query.HasExternalUrl.Value);
        }

        return filtered;
    }

    private static IEnumerable<ModelKit> ApplySort(
        IEnumerable<ModelKit> kits,
        ModelKitListQuery query)
    {
        var descending = query.SortDirection == SortDirection.Descending;

        IOrderedEnumerable<ModelKit> ordered = query.SortBy switch
        {
            ModelKitSortField.Manufacturer => descending
                ? kits.OrderByDescending(modelKit => modelKit.Manufacturer == null ? null : modelKit.Manufacturer.Name)
                : kits.OrderBy(modelKit => modelKit.Manufacturer == null ? null : modelKit.Manufacturer.Name),
            ModelKitSortField.Scale => descending
                ? kits.OrderByDescending(modelKit => modelKit.Scale == null ? null : modelKit.Scale.Name)
                : kits.OrderBy(modelKit => modelKit.Scale == null ? null : modelKit.Scale.Name),
            ModelKitSortField.KitKind => descending
                ? kits.OrderByDescending(modelKit => modelKit.KitKind == null ? null : modelKit.KitKind.Name)
                : kits.OrderBy(modelKit => modelKit.KitKind == null ? null : modelKit.KitKind.Name),
            ModelKitSortField.Status => descending
                ? kits.OrderByDescending(modelKit => modelKit.Status.ToDisplayName())
                : kits.OrderBy(modelKit => modelKit.Status.ToDisplayName()),
            ModelKitSortField.Seller => descending
                ? kits.OrderByDescending(modelKit => modelKit.Seller?.Name)
                : kits.OrderBy(modelKit => modelKit.Seller?.Name),
            ModelKitSortField.BoughtDate => descending
                ? kits.OrderByDescending(modelKit => modelKit.BoughtDate)
                : kits.OrderBy(modelKit => modelKit.BoughtDate),
            ModelKitSortField.Cost => descending
                ? kits.OrderByDescending(modelKit => modelKit.OriginalCostAmount)
                : kits.OrderBy(modelKit => modelKit.OriginalCostAmount),
            ModelKitSortField.UpdatedAt => descending
                ? kits.OrderByDescending(modelKit => modelKit.UpdatedAt)
                : kits.OrderBy(modelKit => modelKit.UpdatedAt),
            _ => descending
                ? kits.OrderByDescending(modelKit => modelKit.Name)
                : kits.OrderBy(modelKit => modelKit.Name)
        };

        return ordered
            .ThenBy(modelKit => modelKit.Name)
            .ThenBy(modelKit => modelKit.Id);
    }

    private static bool MatchesSearch(ModelKit modelKit, string searchText)
    {
        return Contains(modelKit.Name, searchText);
    }

    private static bool Contains(string? value, string searchText)
    {
        return !string.IsNullOrWhiteSpace(value)
            && value.Contains(searchText, StringComparison.CurrentCultureIgnoreCase);
    }

    private async Task<ValidationResult> ValidateAsync(
        ModelKitSaveDto modelKit,
        CancellationToken cancellationToken)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrWhiteSpace(modelKit.Name))
        {
            errors.Add(new ValidationError(nameof(modelKit.Name), "Kit name is required."));
        }
        else if (modelKit.Name.Trim().Length > 200)
        {
            errors.Add(new ValidationError(nameof(modelKit.Name), "Kit name must be 200 characters or fewer."));
        }

        if (modelKit.ManufacturerCode?.Trim().Length > 100)
        {
            errors.Add(new ValidationError(nameof(modelKit.ManufacturerCode), "Manufacturer code must be 100 characters or fewer."));
        }

        if (modelKit.ExternalUrl?.Trim().Length > 2048)
        {
            errors.Add(new ValidationError(nameof(modelKit.ExternalUrl), "External URL must be 2048 characters or fewer."));
        }
        else if (!string.IsNullOrWhiteSpace(modelKit.ExternalUrl)
            && (!Uri.TryCreate(modelKit.ExternalUrl.Trim(), UriKind.Absolute, out var externalUri)
                || externalUri.Scheme is not ("http" or "https")))
        {
            errors.Add(new ValidationError(nameof(modelKit.ExternalUrl), "External URL must be a valid HTTP or HTTPS URL."));
        }

        if (modelKit.Notes?.Trim().Length > 4000)
        {
            errors.Add(new ValidationError(nameof(modelKit.Notes), "Notes must be 4000 characters or fewer."));
        }

        if (!Enum.IsDefined(modelKit.Status))
        {
            errors.Add(new ValidationError(nameof(modelKit.Status), "Kit status is not valid."));
        }

        AddNonNegativeError(errors, modelKit.OriginalCostAmount, nameof(modelKit.OriginalCostAmount));
        AddNonNegativeError(errors, modelKit.CostUsd, nameof(modelKit.CostUsd));
        AddNonNegativeError(errors, modelKit.CostEur, nameof(modelKit.CostEur));
        AddNonNegativeError(errors, modelKit.CostLocal, nameof(modelKit.CostLocal));

        if (modelKit.OriginalCostAmount.HasValue && !modelKit.OriginalCostCurrency.HasValue)
        {
            errors.Add(new ValidationError(nameof(modelKit.OriginalCostCurrency), "Original cost currency is required when original cost amount is entered."));
        }

        if (!string.IsNullOrWhiteSpace(modelKit.LocalCurrencyCode)
            && !CurrencyCode.TryCreate(modelKit.LocalCurrencyCode, out _))
        {
            errors.Add(new ValidationError(nameof(modelKit.LocalCurrencyCode), "Local currency code must be a three-letter ISO 4217 currency code."));
        }

        if (modelKit.ManufacturerId.HasValue)
        {
            await ValidateOptionalLookupAsync(manufacturers, modelKit.ManufacturerId.Value, nameof(modelKit.ManufacturerId), errors, cancellationToken);
        }

        if (modelKit.ScaleId.HasValue)
        {
            await ValidateOptionalLookupAsync(scales, modelKit.ScaleId.Value, nameof(modelKit.ScaleId), errors, cancellationToken);
        }

        if (modelKit.KitKindId.HasValue)
        {
            await ValidateOptionalLookupAsync(kitKinds, modelKit.KitKindId.Value, nameof(modelKit.KitKindId), errors, cancellationToken);
        }

        if (modelKit.SellerId.HasValue)
        {
            await ValidateOptionalLookupAsync(sellers, modelKit.SellerId.Value, nameof(modelKit.SellerId), errors, cancellationToken);
        }

        return errors.Count == 0
            ? ValidationResult.Valid
            : ValidationResult.FromErrors(errors);
    }

    private static async Task ValidateOptionalLookupAsync<TLookup>(
        ILookupStore<TLookup> store,
        int id,
        string field,
        ICollection<ValidationError> errors,
        CancellationToken cancellationToken)
        where TLookup : LookupEntity
    {
        if (id <= 0)
        {
            errors.Add(new ValidationError(field, "Selected value was not found."));
            return;
        }

        var lookup = await store.GetByIdAsync(id, cancellationToken);
        if (lookup is null)
        {
            errors.Add(new ValidationError(field, "Selected value was not found."));
        }
    }

    private static void AddNonNegativeError(
        ICollection<ValidationError> errors,
        decimal? value,
        string field)
    {
        if (value < 0)
        {
            errors.Add(new ValidationError(field, "Amount cannot be negative."));
        }
    }

    private static ModelKit CreateEntity(ModelKitSaveDto source)
    {
        return new ModelKit
        {
            Name = source.Name.Trim(),
            ManufacturerId = source.ManufacturerId,
            ManufacturerCode = ToNullIfWhiteSpace(source.ManufacturerCode),
            ScaleId = source.ScaleId,
            KitKindId = source.KitKindId,
            Status = source.Status,
            SellerId = source.SellerId,
            BoughtDate = source.BoughtDate,
            OriginalCostAmount = source.OriginalCostAmount,
            OriginalCostCurrency = source.OriginalCostCurrency,
            CostUsd = source.CostUsd,
            CostEur = source.CostEur,
            CostLocal = source.CostLocal,
            LocalCurrencyCode = GetLocalCurrencyCode(source.LocalCurrencyCode),
            ExchangeRateUpdatedAt = source.ExchangeRateUpdatedAt,
            ExternalUrl = ToNullIfWhiteSpace(source.ExternalUrl),
            Notes = ToNullIfWhiteSpace(source.Notes)
        };
    }

    private static string? ToNullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static ModelKitListItemDto MapListItem(ModelKit modelKit)
    {
        return new ModelKitListItemDto
        {
            Id = modelKit.Id,
            Name = modelKit.Name,
            Manufacturer = modelKit.Manufacturer?.Name ?? string.Empty,
            ManufacturerCode = modelKit.ManufacturerCode,
            Scale = modelKit.Scale?.Name ?? string.Empty,
            KitKind = modelKit.KitKind?.Name ?? string.Empty,
            Status = modelKit.Status,
            StatusDisplayName = modelKit.Status.ToDisplayName(),
            Seller = modelKit.Seller?.Name,
            BoughtDate = modelKit.BoughtDate,
            OriginalCostAmount = modelKit.OriginalCostAmount,
            OriginalCostCurrency = modelKit.OriginalCostCurrency,
            CostUsd = modelKit.CostUsd,
            CostEur = modelKit.CostEur,
            CostLocal = modelKit.CostLocal,
            LocalCurrencyCode = modelKit.LocalCurrencyCode,
            ExternalUrl = modelKit.ExternalUrl,
            UpdatedAt = modelKit.UpdatedAt
        };
    }

    private static ModelKitDetailsDto MapDetails(ModelKit modelKit)
    {
        return new ModelKitDetailsDto
        {
            Id = modelKit.Id,
            Name = modelKit.Name,
            ManufacturerId = modelKit.ManufacturerId,
            Manufacturer = modelKit.Manufacturer?.Name ?? string.Empty,
            ManufacturerCode = modelKit.ManufacturerCode,
            ScaleId = modelKit.ScaleId,
            Scale = modelKit.Scale?.Name ?? string.Empty,
            KitKindId = modelKit.KitKindId,
            KitKind = modelKit.KitKind?.Name ?? string.Empty,
            Status = modelKit.Status,
            StatusDisplayName = modelKit.Status.ToDisplayName(),
            SellerId = modelKit.SellerId,
            Seller = modelKit.Seller?.Name,
            BoughtDate = modelKit.BoughtDate,
            OriginalCostAmount = modelKit.OriginalCostAmount,
            OriginalCostCurrency = modelKit.OriginalCostCurrency,
            CostUsd = modelKit.CostUsd,
            CostEur = modelKit.CostEur,
            CostLocal = modelKit.CostLocal,
            LocalCurrencyCode = modelKit.LocalCurrencyCode,
            ExchangeRateUpdatedAt = modelKit.ExchangeRateUpdatedAt,
            ExternalUrl = modelKit.ExternalUrl,
            Notes = modelKit.Notes,
            CreatedAt = modelKit.CreatedAt,
            UpdatedAt = modelKit.UpdatedAt
        };
    }

    private string GetLocalCurrencyCode(string? localCurrencyCode)
    {
        if (CurrencyCode.TryCreate(localCurrencyCode, out var parsedLocalCurrencyCode))
        {
            return parsedLocalCurrencyCode.Value;
        }

        CurrencyOptionsValidator.ValidateAndNormalize(currencyOptions);

        return currencyOptions.LocalCurrency;
    }
}
