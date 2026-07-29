using ModelKitManager.Application.Persistence;
using ModelKitManager.Application.Results;
using ModelKitManager.Domain.Entities;

namespace ModelKitManager.Application.Workshop;

public sealed class WorkshopLookupService : IWorkshopLookupService
{
    private const int MaxNameLength = 100;
    private const int MaxDescriptionLength = 1000;

    private readonly ILookupStore<ToolCategory> _toolCategories;
    private readonly ILookupStore<ConsumableCategory> _consumableCategories;
    private readonly ILookupStore<StorageLocation> _storageLocations;
    private readonly IWorkshopStore _workshop;

    public WorkshopLookupService(
        ILookupStore<ToolCategory> toolCategories,
        ILookupStore<ConsumableCategory> consumableCategories,
        ILookupStore<StorageLocation> storageLocations,
        IWorkshopStore workshop)
    {
        _toolCategories = toolCategories;
        _consumableCategories = consumableCategories;
        _storageLocations = storageLocations;
        _workshop = workshop;
    }

    public Task<IReadOnlyList<WorkshopLookupValueDto>> ListAsync(
        WorkshopLookupType lookupType,
        bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        return lookupType switch
        {
            WorkshopLookupType.ToolCategory =>
                ListAsync(_toolCategories, activeOnly, cancellationToken),
            WorkshopLookupType.ConsumableCategory =>
                ListAsync(_consumableCategories, activeOnly, cancellationToken),
            WorkshopLookupType.StorageLocation =>
                ListAsync(_storageLocations, activeOnly, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(lookupType), lookupType, null)
        };
    }

    public Task<WorkshopSaveResult<WorkshopLookupValueDto>> CreateAsync(
        WorkshopLookupType lookupType,
        WorkshopLookupSaveDto value,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        return lookupType switch
        {
            WorkshopLookupType.ToolCategory =>
                CreateAsync<ToolCategory>(_toolCategories, value, cancellationToken),
            WorkshopLookupType.ConsumableCategory =>
                CreateAsync<ConsumableCategory>(_consumableCategories, value, cancellationToken),
            WorkshopLookupType.StorageLocation =>
                CreateAsync<StorageLocation>(_storageLocations, value, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(lookupType), lookupType, null)
        };
    }

    public Task<WorkshopSaveResult<WorkshopLookupValueDto>> UpdateAsync(
        WorkshopLookupType lookupType,
        int id,
        WorkshopLookupSaveDto value,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        return lookupType switch
        {
            WorkshopLookupType.ToolCategory =>
                UpdateAsync<ToolCategory>(_toolCategories, id, value, cancellationToken),
            WorkshopLookupType.ConsumableCategory =>
                UpdateAsync<ConsumableCategory>(_consumableCategories, id, value, cancellationToken),
            WorkshopLookupType.StorageLocation =>
                UpdateAsync<StorageLocation>(_storageLocations, id, value, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(lookupType), lookupType, null)
        };
    }

    public async Task<DeleteWorkshopLookupResult> DeleteAsync(
        WorkshopLookupType lookupType,
        int id,
        CancellationToken cancellationToken = default)
    {
        if (id <= 0)
        {
            return DeleteWorkshopLookupResult.Missing;
        }

        if (lookupType == WorkshopLookupType.ToolCategory
            && await _workshop.ToolCategoryIsReferencedAsync(id, cancellationToken))
        {
            return DeleteWorkshopLookupResult.Referenced;
        }

        if (lookupType == WorkshopLookupType.ConsumableCategory
            && await _workshop.ConsumableCategoryIsReferencedAsync(
                id,
                cancellationToken))
        {
            return DeleteWorkshopLookupResult.Referenced;
        }

        var deleted = lookupType switch
        {
            WorkshopLookupType.ToolCategory =>
                await _toolCategories.DeleteAsync(id, cancellationToken),
            WorkshopLookupType.ConsumableCategory =>
                await _consumableCategories.DeleteAsync(id, cancellationToken),
            WorkshopLookupType.StorageLocation =>
                await _storageLocations.DeleteAsync(id, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(lookupType), lookupType, null)
        };

        return deleted
            ? DeleteWorkshopLookupResult.Deleted
            : DeleteWorkshopLookupResult.Missing;
    }

    private static async Task<IReadOnlyList<WorkshopLookupValueDto>> ListAsync<TLookup>(
        ILookupStore<TLookup> store,
        bool activeOnly,
        CancellationToken cancellationToken)
        where TLookup : WorkshopLookupEntity
    {
        var lookups = await store.ListAsync(activeOnly, cancellationToken);

        return lookups
            .OrderBy(lookup => lookup.SortOrder)
            .ThenBy(lookup => lookup.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(lookup => lookup.Id)
            .Select(Map)
            .ToArray();
    }

    private static async Task<WorkshopSaveResult<WorkshopLookupValueDto>> CreateAsync<TLookup>(
        ILookupStore<TLookup> store,
        WorkshopLookupSaveDto value,
        CancellationToken cancellationToken)
        where TLookup : WorkshopLookupEntity, new()
    {
        var validation = await ValidateAsync(store, value, null, cancellationToken);
        if (!validation.IsValid)
        {
            return WorkshopSaveResult<WorkshopLookupValueDto>.Invalid(validation);
        }

        var saved = await store.AddAsync(CreateEntity<TLookup>(value), cancellationToken);

        return WorkshopSaveResult<WorkshopLookupValueDto>.Success(Map(saved));
    }

    private static async Task<WorkshopSaveResult<WorkshopLookupValueDto>> UpdateAsync<TLookup>(
        ILookupStore<TLookup> store,
        int id,
        WorkshopLookupSaveDto value,
        CancellationToken cancellationToken)
        where TLookup : WorkshopLookupEntity, new()
    {
        if (id <= 0 || await store.GetByIdAsync(id, cancellationToken) is null)
        {
            return WorkshopSaveResult<WorkshopLookupValueDto>.Missing();
        }

        var validation = await ValidateAsync(store, value, id, cancellationToken);
        if (!validation.IsValid)
        {
            return WorkshopSaveResult<WorkshopLookupValueDto>.Invalid(validation);
        }

        var entity = CreateEntity<TLookup>(value);
        entity.Id = id;

        if (!await store.UpdateAsync(entity, cancellationToken))
        {
            return WorkshopSaveResult<WorkshopLookupValueDto>.Missing();
        }

        var saved = await store.GetByIdAsync(id, cancellationToken);

        return saved is null
            ? WorkshopSaveResult<WorkshopLookupValueDto>.Missing()
            : WorkshopSaveResult<WorkshopLookupValueDto>.Success(Map(saved));
    }

    private static async Task<ValidationResult> ValidateAsync<TLookup>(
        ILookupStore<TLookup> store,
        WorkshopLookupSaveDto value,
        int? excludingId,
        CancellationToken cancellationToken)
        where TLookup : WorkshopLookupEntity
    {
        var errors = new List<ValidationError>();
        var name = string.IsNullOrWhiteSpace(value.Name) ? string.Empty : value.Name.Trim();

        if (name.Length == 0)
        {
            errors.Add(new ValidationError(nameof(value.Name), "Name is required."));
        }
        else if (name.Length > MaxNameLength)
        {
            errors.Add(new ValidationError(
                nameof(value.Name),
                $"Name must be {MaxNameLength} characters or fewer."));
        }
        else if (await store.NameExistsAsync(name, excludingId, cancellationToken))
        {
            errors.Add(new ValidationError(
                nameof(value.Name),
                "A value with this name already exists."));
        }

        if (value.Description?.Trim().Length > MaxDescriptionLength)
        {
            errors.Add(new ValidationError(
                nameof(value.Description),
                $"Description must be {MaxDescriptionLength} characters or fewer."));
        }

        return errors.Count == 0
            ? ValidationResult.Valid
            : ValidationResult.FromErrors(errors);
    }

    private static TLookup CreateEntity<TLookup>(WorkshopLookupSaveDto source)
        where TLookup : WorkshopLookupEntity, new()
    {
        return new TLookup
        {
            Name = source.Name.Trim(),
            Description = ToNullIfWhiteSpace(source.Description),
            SortOrder = source.SortOrder,
            IsActive = source.IsActive
        };
    }

    private static WorkshopLookupValueDto Map(WorkshopLookupEntity lookup)
    {
        return new WorkshopLookupValueDto(
            lookup.Id,
            lookup.Name,
            lookup.Description,
            lookup.SortOrder,
            lookup.IsActive,
            lookup.CreatedAt,
            lookup.UpdatedAt);
    }

    private static string? ToNullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
