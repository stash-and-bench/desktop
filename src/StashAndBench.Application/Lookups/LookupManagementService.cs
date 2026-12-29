using StashAndBench.Application.Persistence;
using StashAndBench.Application.Results;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Scales;

namespace StashAndBench.Application.Lookups;

public sealed class LookupManagementService
    : ILookupManagementService
{
    private readonly ILookupStore<Manufacturer> _manufacturers;
    private readonly ILookupStore<Scale> _scales;
    private readonly ILookupStore<Seller> _sellers;
    private readonly ILookupStore<KitKind> _kitKinds;
    private readonly IScaleMergeStore _scaleMerges;
    private readonly ScaleAssignmentGate _scaleAssignments;

    public LookupManagementService(
        ILookupStore<Manufacturer> manufacturers,
        ILookupStore<Scale> scales,
        ILookupStore<Seller> sellers,
        ILookupStore<KitKind> kitKinds,
        IScaleMergeStore scaleMerges,
        ScaleAssignmentGate scaleAssignments)
    {
        _manufacturers = manufacturers;
        _scales = scales;
        _sellers = sellers;
        _kitKinds = kitKinds;
        _scaleMerges = scaleMerges;
        _scaleAssignments = scaleAssignments;
    }

    private const int MaxNameLength = 100;

    public Task<ScaleMergePreview?> PreviewScaleMergeAsync(LookupValueDto source, LookupValueDto target,
        CancellationToken cancellationToken = default) =>
        ScaleMergePreview.CanMerge(source, target)
            ? _scaleMerges.PreviewAsync(source, target, cancellationToken)
            : Task.FromResult<ScaleMergePreview?>(null);

    public async Task<bool> TryMergeScalesAsync(ScaleMergePreview preview, CancellationToken cancellationToken = default)
    {
        if (!ScaleMergePreview.CanMerge(preview.Source, preview.Target)) return false;
        using var assignment = _scaleAssignments.TryEnterMerge(cancellationToken);
        return assignment is not null && await _scaleMerges.TryMergeAsync(preview, cancellationToken);
    }

    public Task<IReadOnlyList<LookupValueDto>> ListAsync(
        LookupType lookupType,
        bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        return lookupType switch
        {
            LookupType.Manufacturer => ListAsync(_manufacturers, activeOnly, cancellationToken),
            LookupType.Scale => ListScalesAsync(activeOnly, cancellationToken),
            LookupType.Seller => SellerLookupQuery.ListAsync(_sellers, activeOnly, Map, cancellationToken),
            LookupType.KitKind => ListAsync(_kitKinds, activeOnly, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(lookupType), lookupType, null)
        };
    }

    public Task<SaveLookupResult> CreateAsync(
        LookupType lookupType,
        string name,
        CancellationToken cancellationToken = default)
    {
        return lookupType switch
        {
            LookupType.Manufacturer => CreateAsync(_manufacturers, name, cancellationToken),
            LookupType.Scale => CreateAsync(_scales, name, cancellationToken),
            LookupType.Seller => CreateAsync(_sellers, name, cancellationToken),
            LookupType.KitKind => CreateAsync(_kitKinds, name, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(lookupType), lookupType, null)
        };
    }

    public Task<SaveLookupResult> UpdateAsync(
        LookupType lookupType,
        int id,
        string name,
        CancellationToken cancellationToken = default)
    {
        return lookupType switch
        {
            LookupType.Manufacturer => UpdateAsync(_manufacturers, id, name, cancellationToken),
            LookupType.Scale => UpdateAsync(_scales, id, name, cancellationToken),
            LookupType.Seller => UpdateAsync(_sellers, id, name, cancellationToken),
            LookupType.KitKind => UpdateAsync(_kitKinds, id, name, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(lookupType), lookupType, null)
        };
    }

    public Task<SetLookupActiveResult> SetActiveAsync(
        LookupType lookupType,
        int id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        return lookupType switch
        {
            LookupType.Manufacturer => SetActiveAsync(_manufacturers, id, isActive, cancellationToken),
            LookupType.Scale => SetActiveAsync(_scales, id, isActive, cancellationToken),
            LookupType.Seller => SetActiveAsync(_sellers, id, isActive, cancellationToken),
            LookupType.KitKind => SetActiveAsync(_kitKinds, id, isActive, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(lookupType), lookupType, null)
        };
    }

    private static async Task<IReadOnlyList<LookupValueDto>> ListAsync<TLookup>(
        ILookupStore<TLookup> store,
        bool activeOnly,
        CancellationToken cancellationToken)
        where TLookup : LookupEntity
    {
        var lookups = await store.ListAsync(activeOnly, cancellationToken);

        return lookups.Select(Map).ToArray();
    }

    private async Task<IReadOnlyList<LookupValueDto>> ListScalesAsync(
        bool activeOnly,
        CancellationToken cancellationToken)
    {
        var lookups = await _scales.ListAsync(activeOnly, cancellationToken);

        return lookups
            .OrderBy(lookup => lookup.Name, ModelScaleComparer.Instance)
            .ThenBy(lookup => lookup.Id)
            .Select(Map)
            .ToArray();
    }

    private static async Task<SaveLookupResult> CreateAsync<TLookup>(
        ILookupStore<TLookup> store,
        string name,
        CancellationToken cancellationToken)
        where TLookup : LookupEntity, new()
    {
        var validation = await ValidateNameAsync(store, name, null, cancellationToken);
        if (!validation.IsValid)
        {
            return SaveLookupResult.Invalid(validation);
        }

        var lookup = await store.AddAsync(
            new TLookup
            {
                Name = name.Trim(),
                IsActive = true
            },
            cancellationToken);

        return SaveLookupResult.Success(Map(lookup));
    }

    private static async Task<SaveLookupResult> UpdateAsync<TLookup>(
        ILookupStore<TLookup> store,
        int id,
        string name,
        CancellationToken cancellationToken)
        where TLookup : LookupEntity, new()
    {
        if (id <= 0)
        {
            return SaveLookupResult.Missing();
        }

        var existing = await store.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return SaveLookupResult.Missing();
        }

        var validation = await ValidateNameAsync(store, name, id, cancellationToken);
        if (!validation.IsValid)
        {
            return SaveLookupResult.Invalid(validation);
        }

        var updated = await store.UpdateAsync(
            new TLookup
            {
                Id = id,
                Name = name.Trim(),
                IsActive = existing.IsActive
            },
            cancellationToken);

        if (!updated)
        {
            return SaveLookupResult.Missing();
        }

        var saved = await store.GetByIdAsync(id, cancellationToken);

        return saved is null
            ? SaveLookupResult.Missing()
            : SaveLookupResult.Success(Map(saved));
    }

    private static async Task<SetLookupActiveResult> SetActiveAsync<TLookup>(
        ILookupStore<TLookup> store,
        int id,
        bool isActive,
        CancellationToken cancellationToken)
        where TLookup : LookupEntity, new()
    {
        if (id <= 0)
        {
            return SetLookupActiveResult.Missing();
        }

        var existing = await store.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return SetLookupActiveResult.Missing();
        }

        if (existing.IsActive == isActive)
        {
            return SetLookupActiveResult.Success(Map(existing));
        }

        var updated = await store.UpdateAsync(
            new TLookup
            {
                Id = id,
                Name = existing.Name,
                IsActive = isActive
            },
            cancellationToken);

        if (!updated)
        {
            return SetLookupActiveResult.Missing();
        }

        var saved = await store.GetByIdAsync(id, cancellationToken);

        return saved is null
            ? SetLookupActiveResult.Missing()
            : SetLookupActiveResult.Success(Map(saved));
    }

    private static async Task<ValidationResult> ValidateNameAsync<TLookup>(
        ILookupStore<TLookup> store,
        string name,
        int? excludingId,
        CancellationToken cancellationToken)
        where TLookup : LookupEntity
    {
        var errors = new List<ValidationError>();
        var trimmedName = string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();

        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            errors.Add(new ValidationError("Name", "Name is required."));
        }
        else if (trimmedName.Length > MaxNameLength)
        {
            errors.Add(new ValidationError("Name", $"Name must be {MaxNameLength} characters or fewer."));
        }
        else if (await store.NameExistsAsync(trimmedName, excludingId, cancellationToken))
        {
            errors.Add(new ValidationError("Name", "A value with this name already exists."));
        }

        return errors.Count == 0
            ? ValidationResult.Valid
            : ValidationResult.FromErrors(errors);
    }

    private static LookupValueDto Map(LookupEntity lookup)
    {
        return new LookupValueDto(
            lookup.Id,
            lookup.Name,
            lookup.IsActive,
            lookup.CreatedAt,
            lookup.UpdatedAt);
    }
}
