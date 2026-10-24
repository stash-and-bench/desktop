using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Application.Results;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;
using ModelKitManager.Domain.Workshop;

namespace ModelKitManager.Application.Workshop;

public sealed class WorkshopService : IWorkshopService
{
    private const int MaxNameLength = 200;
    private const int MaxProductCodeLength = 100;
    private const int MaxDescriptionLength = 2000;
    private const int MaxNotesLength = 4000;
    private const int MaxUrlLength = 2048;
    private const int MaxSerialNumberLength = 200;
    private const int MaxPerformedByLength = 200;
    private const int MaintenanceUpcomingWindowDays = 30;
    private const int ExpiringSoonWindowDays = 30;
    private const int RelationshipCandidateLimit = 50;

    private readonly IWorkshopStore _workshop;
    private readonly ILookupStore<Manufacturer> _manufacturers;
    private readonly ILookupStore<Seller> _sellers;
    private readonly ILookupStore<ToolCategory> _toolCategories;
    private readonly ILookupStore<ConsumableCategory> _consumableCategories;
    private readonly ILookupStore<StorageLocation> _storageLocations;
    private readonly TimeProvider _timeProvider;

    public WorkshopService(
        IWorkshopStore workshop,
        ILookupStore<Manufacturer> manufacturers,
        ILookupStore<Seller> sellers,
        ILookupStore<ToolCategory> toolCategories,
        ILookupStore<ConsumableCategory> consumableCategories,
        ILookupStore<StorageLocation> storageLocations,
        TimeProvider timeProvider)
    {
        _workshop = workshop;
        _manufacturers = manufacturers;
        _sellers = sellers;
        _toolCategories = toolCategories;
        _consumableCategories = consumableCategories;
        _storageLocations = storageLocations;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<ToolListItemDto>> ListToolItemsAsync(
        ToolListQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        var tools = await _workshop.ListToolItemsAsync(
            query ?? new ToolListQuery(),
            cancellationToken);
        var today = GetLocalToday();

        return tools
            .Select(tool => tool with
            {
                MaintenanceState = ToolMaintenanceSummaryCalculator.Calculate(
                    tool.IsMaintenanceTrackingEnabled,
                    tool.NextMaintenanceDate,
                    today)
            })
            .ToArray();
    }

    public async Task<ToolDetailsDto?> GetToolDetailsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var tool = await _workshop.GetToolDetailsAsync(id, cancellationToken);
        if (tool is null)
        {
            return null;
        }

        var today = GetLocalToday();

        return tool with
        {
            WarrantyState = ToolWarrantyStateCalculator.Calculate(
                tool.WarrantyExpirationDate,
                today),
            MaintenanceState = ToolMaintenanceSummaryCalculator.Calculate(
                tool.IsMaintenanceTrackingEnabled,
                tool.NextMaintenanceDate,
                today)
        };
    }

    public Task<IReadOnlyList<Tool>> ListToolsAsync(
        CancellationToken cancellationToken = default)
    {
        return _workshop.ListToolsAsync(cancellationToken);
    }

    public Task<Tool?> GetToolAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return _workshop.GetToolAsync(id, cancellationToken);
    }

    public async Task<WorkshopSaveResult<Tool>> CreateToolAsync(
        Tool tool,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tool);

        var validation = await ValidateToolAsync(tool, cancellationToken);
        if (!validation.IsValid)
        {
            return WorkshopSaveResult<Tool>.Invalid(validation);
        }

        var saved = await _workshop.AddToolAsync(CreateTool(tool), cancellationToken);

        return WorkshopSaveResult<Tool>.Success(saved);
    }

    public async Task<WorkshopSaveResult<Tool>> UpdateToolAsync(
        int id,
        Tool tool,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tool);

        if (id <= 0 || !await _workshop.ToolExistsAsync(id, cancellationToken))
        {
            return WorkshopSaveResult<Tool>.Missing();
        }

        var validation = await ValidateToolAsync(tool, cancellationToken);
        if (!validation.IsValid)
        {
            return WorkshopSaveResult<Tool>.Invalid(validation);
        }

        var entity = CreateTool(tool);
        entity.Id = id;

        if (!await _workshop.UpdateToolAsync(entity, cancellationToken))
        {
            return WorkshopSaveResult<Tool>.Missing();
        }

        var saved = await _workshop.GetToolAsync(id, cancellationToken);

        return saved is null
            ? WorkshopSaveResult<Tool>.Missing()
            : WorkshopSaveResult<Tool>.Success(saved);
    }

    public Task<bool> DeleteToolAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return _workshop.DeleteToolAsync(id, cancellationToken);
    }

    public Task<IReadOnlyList<ToolMaintenanceRecord>> ListMaintenanceRecordsAsync(
        int toolId,
        CancellationToken cancellationToken = default)
    {
        return _workshop.ListMaintenanceRecordsAsync(toolId, cancellationToken);
    }

    public Task<IReadOnlyList<ToolMaintenanceRecordDto>> ListMaintenanceHistoryAsync(
        int toolId,
        CancellationToken cancellationToken = default)
    {
        return _workshop.ListMaintenanceHistoryAsync(toolId, cancellationToken);
    }

    public Task<ToolMaintenanceRecordDto?> GetMaintenanceRecordDetailsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return _workshop.GetMaintenanceRecordDetailsAsync(id, cancellationToken);
    }

    public async Task<IReadOnlyList<MaintenanceDueItemDto>> ListMaintenanceDueAsync(
        MaintenanceDueQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        var today = GetLocalToday();
        var items = await _workshop.ListMaintenanceDueItemsAsync(
            query ?? new MaintenanceDueQuery(),
            today,
            today.AddDays(MaintenanceUpcomingWindowDays),
            cancellationToken);

        return items
            .Select(item => item with
            {
                MaintenanceState = ToolMaintenanceSummaryCalculator.Calculate(
                    isTrackingEnabled: true,
                    item.NextMaintenanceDate,
                    today),
                DaysUntilDue = item.NextMaintenanceDate.DayNumber - today.DayNumber
            })
            .ToArray();
    }

    public async Task<WorkshopSaveResult<ToolMaintenanceRecord>> CreateMaintenanceRecordAsync(
        ToolMaintenanceRecord maintenanceRecord,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(maintenanceRecord);

        var validation = await ValidateMaintenanceRecordAsync(
            maintenanceRecord,
            cancellationToken);
        if (!validation.IsValid)
        {
            return WorkshopSaveResult<ToolMaintenanceRecord>.Invalid(validation);
        }

        var saved = await _workshop.AddMaintenanceRecordAsync(
            CreateMaintenanceRecord(maintenanceRecord),
            cancellationToken);

        return WorkshopSaveResult<ToolMaintenanceRecord>.Success(saved);
    }

    public async Task<WorkshopSaveResult<ToolMaintenanceRecord>> UpdateMaintenanceRecordAsync(
        int id,
        ToolMaintenanceRecord maintenanceRecord,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(maintenanceRecord);

        if (id <= 0
            || await _workshop.GetMaintenanceRecordAsync(id, cancellationToken) is null)
        {
            return WorkshopSaveResult<ToolMaintenanceRecord>.Missing();
        }

        var validation = await ValidateMaintenanceRecordAsync(
            maintenanceRecord,
            cancellationToken);
        if (!validation.IsValid)
        {
            return WorkshopSaveResult<ToolMaintenanceRecord>.Invalid(validation);
        }

        var entity = CreateMaintenanceRecord(maintenanceRecord);
        entity.Id = id;

        if (!await _workshop.UpdateMaintenanceRecordAsync(entity, cancellationToken))
        {
            return WorkshopSaveResult<ToolMaintenanceRecord>.Missing();
        }

        var saved = await _workshop.GetMaintenanceRecordAsync(id, cancellationToken);

        return saved is null
            ? WorkshopSaveResult<ToolMaintenanceRecord>.Missing()
            : WorkshopSaveResult<ToolMaintenanceRecord>.Success(saved);
    }

    public Task<bool> DeleteMaintenanceRecordAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return _workshop.DeleteMaintenanceRecordAsync(id, cancellationToken);
    }

    public Task<IReadOnlyList<Consumable>> ListConsumablesAsync(
        CancellationToken cancellationToken = default)
    {
        return _workshop.ListConsumablesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ConsumableListItemDto>> ListConsumableItemsAsync(
        ConsumableListQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        var today = GetLocalToday();
        var items = await _workshop.ListConsumableItemsAsync(
            query ?? new ConsumableListQuery(),
            today,
            today.AddDays(ExpiringSoonWindowDays),
            cancellationToken);

        return items
            .Select(item => item with
            {
                StockState = ConsumableStockStateCalculator.Calculate(
                    new Consumable
                    {
                        TrackingMode = item.TrackingMode,
                        CurrentQuantity = item.CurrentQuantity,
                        MinimumQuantity = item.MinimumQuantity,
                        ApproximateLevel = item.ApproximateLevel
                    }),
                ExpirationState = ConsumableExpirationStateCalculator.Calculate(
                    item.ExpirationDate,
                    today,
                    ExpiringSoonWindowDays)
            })
            .ToArray();
    }

    public async Task<ConsumableDetailsDto?> GetConsumableDetailsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var details = await _workshop.GetConsumableDetailsAsync(
            id,
            cancellationToken);
        if (details is null)
        {
            return null;
        }

        var today = GetLocalToday();
        return details with
        {
            StockState = ConsumableStockStateCalculator.Calculate(
                new Consumable
                {
                    TrackingMode = details.TrackingMode,
                    CurrentQuantity = details.CurrentQuantity,
                    MinimumQuantity = details.MinimumQuantity,
                    ApproximateLevel = details.ApproximateLevel
                }),
            ExpirationState = ConsumableExpirationStateCalculator.Calculate(
                details.ExpirationDate,
                today,
                ExpiringSoonWindowDays)
        };
    }

    public Task<Consumable?> GetConsumableAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return _workshop.GetConsumableAsync(id, cancellationToken);
    }

    public async Task<WorkshopSaveResult<Consumable>> CreateConsumableAsync(
        Consumable consumable,
        CancellationToken cancellationToken = default)
    {
        return await CreateConsumableAsync(
            consumable,
            photo: null,
            cancellationToken);
    }

    public async Task<WorkshopSaveResult<Consumable>> CreateConsumableAsync(
        Consumable consumable,
        ProcessedConsumablePhoto? photo,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consumable);
        if (photo is not null)
        {
            ProcessedConsumablePhotoValidator.Validate(photo);
        }

        var validation = await ValidateConsumableAsync(consumable, cancellationToken);
        if (!validation.IsValid)
        {
            return WorkshopSaveResult<Consumable>.Invalid(validation);
        }

        var saved = await _workshop.AddConsumableAsync(
            CreateConsumable(consumable),
            photo,
            cancellationToken);

        return WorkshopSaveResult<Consumable>.Success(saved);
    }

    public async Task<WorkshopSaveResult<Consumable>> UpdateConsumableAsync(
        int id,
        Consumable consumable,
        CancellationToken cancellationToken = default)
    {
        return await UpdateConsumableAsync(
            id,
            consumable,
            ConsumablePhotoChange.Unchanged,
            cancellationToken);
    }

    public async Task<WorkshopSaveResult<Consumable>> UpdateConsumableAsync(
        int id,
        Consumable consumable,
        ConsumablePhotoChange photoChange,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consumable);
        ArgumentNullException.ThrowIfNull(photoChange);

        if (id <= 0 || !await _workshop.ConsumableExistsAsync(id, cancellationToken))
        {
            return WorkshopSaveResult<Consumable>.Missing();
        }

        var validation = await ValidateConsumableAsync(consumable, cancellationToken);
        if (!validation.IsValid)
        {
            return WorkshopSaveResult<Consumable>.Invalid(validation);
        }

        var entity = CreateConsumable(consumable);
        entity.Id = id;

        if (!await _workshop.UpdateConsumableAsync(
                entity,
                photoChange,
                cancellationToken))
        {
            return WorkshopSaveResult<Consumable>.Missing();
        }

        var saved = await _workshop.GetConsumableAsync(id, cancellationToken);

        return saved is null
            ? WorkshopSaveResult<Consumable>.Missing()
            : WorkshopSaveResult<Consumable>.Success(saved);
    }

    public Task<bool> DeleteConsumableAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return _workshop.DeleteConsumableAsync(id, cancellationToken);
    }

    public async Task<WorkshopSaveResult<Consumable>> AdjustConsumableQuantityAsync(
        int id,
        decimal adjustment,
        CancellationToken cancellationToken = default)
    {
        var consumable = await _workshop.GetConsumableAsync(id, cancellationToken);
        if (consumable is null)
        {
            return WorkshopSaveResult<Consumable>.Missing();
        }

        if (consumable.TrackingMode != ConsumableTrackingMode.ExactQuantity)
        {
            return InvalidConsumableQuickAction(
                nameof(Consumable.TrackingMode),
                "Quantity actions require exact-quantity tracking.");
        }

        if (!consumable.CurrentQuantity.HasValue)
        {
            return InvalidConsumableQuickAction(
                nameof(Consumable.CurrentQuantity),
                "Current quantity is required for exact-quantity tracking.");
        }

        decimal quantity;
        try
        {
            quantity = checked(consumable.CurrentQuantity.Value + adjustment);
        }
        catch (OverflowException)
        {
            return InvalidConsumableQuickAction(
                nameof(Consumable.CurrentQuantity), "The resulting quantity is too large.");
        }

        return await SaveConsumableStockAsync(consumable, quantity, consumable.ApproximateLevel, cancellationToken);
    }

    public async Task<WorkshopSaveResult<Consumable>> SetConsumableQuantityAsync(
        int id,
        decimal quantity,
        CancellationToken cancellationToken = default)
    {
        var consumable = await _workshop.GetConsumableAsync(id, cancellationToken);
        if (consumable is null)
        {
            return WorkshopSaveResult<Consumable>.Missing();
        }

        if (consumable.TrackingMode != ConsumableTrackingMode.ExactQuantity)
        {
            return InvalidConsumableQuickAction(
                nameof(Consumable.TrackingMode),
                "Quantity actions require exact-quantity tracking.");
        }

        if (quantity < 0)
        {
            return InvalidConsumableQuickAction(
                nameof(Consumable.CurrentQuantity),
                "Current quantity cannot be negative.");
        }

        return await SaveConsumableStockAsync(consumable, quantity, consumable.ApproximateLevel, cancellationToken);
    }

    public async Task<WorkshopSaveResult<Consumable>>
        SetConsumableApproximateLevelAsync(
            int id,
            ConsumableApproximateLevel level,
            CancellationToken cancellationToken = default)
    {
        var consumable = await _workshop.GetConsumableAsync(id, cancellationToken);
        if (consumable is null)
        {
            return WorkshopSaveResult<Consumable>.Missing();
        }

        if (consumable.TrackingMode != ConsumableTrackingMode.ApproximateLevel)
        {
            return InvalidConsumableQuickAction(
                nameof(Consumable.TrackingMode),
                "Level actions require approximate-level tracking.");
        }

        if (!Enum.IsDefined(level))
        {
            return InvalidConsumableQuickAction(
                nameof(Consumable.ApproximateLevel),
                "Approximate level is not valid.");
        }

        return await SaveConsumableStockAsync(consumable, consumable.CurrentQuantity, level, cancellationToken);
    }

    private async Task<WorkshopSaveResult<Consumable>> SaveConsumableStockAsync(
        Consumable expected,
        decimal? quantity,
        ConsumableApproximateLevel? level,
        CancellationToken cancellationToken)
    {
        var updated = CreateConsumable(expected);
        updated.Id = expected.Id;
        updated.CreatedAt = expected.CreatedAt;
        updated.LocalCurrencyCode = expected.LocalCurrencyCode;
        updated.CurrentQuantity = quantity;
        updated.ApproximateLevel = level;
        var validation = await ValidateConsumableAsync(updated, cancellationToken);
        if (!validation.IsValid)
        {
            return WorkshopSaveResult<Consumable>.Invalid(validation);
        }

        updated.UpdatedAt = _timeProvider.GetUtcNow();
        if (!await _workshop.TryUpdateConsumableStockAsync(expected, updated, cancellationToken))
        {
            return await _workshop.ConsumableExistsAsync(expected.Id, cancellationToken)
                ? InvalidConsumableQuickAction(nameof(Consumable.CurrentQuantity),
                    "The consumable changed while stock was being updated. Refresh and retry the action.")
                : WorkshopSaveResult<Consumable>.Missing();
        }

        expected.CurrentQuantity = updated.CurrentQuantity;
        expected.ApproximateLevel = updated.ApproximateLevel;
        expected.UpdatedAt = updated.UpdatedAt;
        return WorkshopSaveResult<Consumable>.Success(expected);
    }

    public Task<IReadOnlyList<ToolConsumable>> ListToolConsumablesAsync(
        int toolId,
        CancellationToken cancellationToken = default)
    {
        return _workshop.ListToolConsumablesAsync(toolId, cancellationToken);
    }

    public async Task<WorkshopSaveResult<ToolConsumable>> AddToolConsumableAsync(
        ToolConsumable toolConsumable,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(toolConsumable);

        var errors = new List<ValidationError>();

        if (toolConsumable.ToolId <= 0
            || !await _workshop.ToolExistsAsync(toolConsumable.ToolId, cancellationToken))
        {
            errors.Add(new ValidationError(
                nameof(toolConsumable.ToolId),
                "Selected tool was not found."));
        }

        if (toolConsumable.ConsumableId <= 0
            || !await _workshop.ConsumableExistsAsync(
                toolConsumable.ConsumableId,
                cancellationToken))
        {
            errors.Add(new ValidationError(
                nameof(toolConsumable.ConsumableId),
                "Selected consumable was not found."));
        }

        if (!Enum.IsDefined(toolConsumable.RelationshipType))
        {
            errors.Add(new ValidationError(
                nameof(toolConsumable.RelationshipType),
                "Relationship type is not valid."));
        }

        if (toolConsumable.Notes?.Trim().Length > MaxNotesLength)
        {
            errors.Add(new ValidationError(
                nameof(toolConsumable.Notes),
                $"Notes must be {MaxNotesLength} characters or fewer."));
        }

        if (errors.Count == 0
            && await _workshop.ToolConsumableExistsAsync(
                toolConsumable.ToolId,
                toolConsumable.ConsumableId,
                toolConsumable.RelationshipType,
                cancellationToken))
        {
            errors.Add(new ValidationError(
                nameof(toolConsumable.RelationshipType),
                "This pair is already linked with this relationship type. Choose another type or edit the existing link."));
        }

        if (errors.Count > 0)
        {
            return WorkshopSaveResult<ToolConsumable>.Invalid(
                ValidationResult.FromErrors(errors));
        }

        var saved = await _workshop.AddToolConsumableAsync(
            new ToolConsumable
            {
                ToolId = toolConsumable.ToolId,
                ConsumableId = toolConsumable.ConsumableId,
                RelationshipType = toolConsumable.RelationshipType,
                Notes = ToNullIfWhiteSpace(toolConsumable.Notes)
            },
            cancellationToken);

        return WorkshopSaveResult<ToolConsumable>.Success(saved);
    }

    public Task<bool> DeleteToolConsumableAsync(
        int toolId,
        int consumableId,
        ToolConsumableRelationshipType relationshipType,
        CancellationToken cancellationToken = default)
    {
        return _workshop.DeleteToolConsumableAsync(
            toolId,
            consumableId,
            relationshipType,
            cancellationToken);
    }

    public async Task<IReadOnlyList<ToolConsumableRelationshipDto>>
        ListToolConsumableRelationshipsForToolAsync(
            int toolId,
            CancellationToken cancellationToken = default)
    {
        var relationships =
            await _workshop.ListToolConsumableRelationshipsForToolAsync(
                toolId,
                cancellationToken);

        return relationships.Select(WithCalculatedStockState).ToArray();
    }

    public async Task<IReadOnlyList<ToolConsumableRelationshipDto>>
        ListToolConsumableRelationshipsForConsumableAsync(
            int consumableId,
            CancellationToken cancellationToken = default)
    {
        var relationships =
            await _workshop.ListToolConsumableRelationshipsForConsumableAsync(
                consumableId,
                cancellationToken);

        return relationships.Select(WithCalculatedStockState).ToArray();
    }

    public async Task<IReadOnlyList<ConsumableRelationshipCandidateDto>>
        SearchConsumableRelationshipCandidatesAsync(
            int toolId,
            ToolConsumableRelationshipType relationshipType,
            string? searchText,
            CancellationToken cancellationToken = default)
    {
        if (toolId <= 0 || !Enum.IsDefined(relationshipType))
        {
            return [];
        }

        var candidates =
            await _workshop.SearchConsumableRelationshipCandidatesAsync(
                toolId,
                relationshipType,
                searchText,
                RelationshipCandidateLimit,
                cancellationToken);

        return candidates.Select(WithCalculatedStockState).ToArray();
    }

    public Task<IReadOnlyList<ToolRelationshipCandidateDto>>
        SearchToolRelationshipCandidatesAsync(
            int consumableId,
            ToolConsumableRelationshipType relationshipType,
            string? searchText,
            CancellationToken cancellationToken = default)
    {
        if (consumableId <= 0 || !Enum.IsDefined(relationshipType))
        {
            return Task.FromResult<IReadOnlyList<ToolRelationshipCandidateDto>>(
                []);
        }

        return _workshop.SearchToolRelationshipCandidatesAsync(
            consumableId,
            relationshipType,
            searchText,
            RelationshipCandidateLimit,
            cancellationToken);
    }

    public async Task<WorkshopSaveResult<ToolConsumable>>
        UpdateToolConsumableAsync(
            int toolId,
            int consumableId,
            ToolConsumableRelationshipType originalRelationshipType,
            ToolConsumable toolConsumable,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(toolConsumable);

        var errors = new List<ValidationError>();
        if (toolConsumable.ToolId != toolId
            || toolConsumable.ConsumableId != consumableId)
        {
            errors.Add(new ValidationError(
                nameof(ToolConsumable.ConsumableId),
                "A relationship cannot change its tool or consumable."));
        }

        if (!Enum.IsDefined(originalRelationshipType)
            || !Enum.IsDefined(toolConsumable.RelationshipType))
        {
            errors.Add(new ValidationError(
                nameof(ToolConsumable.RelationshipType),
                "Relationship type is not valid."));
        }

        if (toolConsumable.Notes?.Trim().Length > MaxNotesLength)
        {
            errors.Add(new ValidationError(
                nameof(ToolConsumable.Notes),
                $"Notes must be {MaxNotesLength} characters or fewer."));
        }

        if (errors.Count == 0
            && toolConsumable.RelationshipType != originalRelationshipType
            && await _workshop.ToolConsumableExistsAsync(
                toolId,
                consumableId,
                toolConsumable.RelationshipType,
                cancellationToken))
        {
            errors.Add(new ValidationError(
                nameof(ToolConsumable.RelationshipType),
                "This pair is already linked with this relationship type. Choose another type or edit the existing link."));
        }

        if (errors.Count > 0)
        {
            return WorkshopSaveResult<ToolConsumable>.Invalid(
                ValidationResult.FromErrors(errors));
        }

        var saved = await _workshop.UpdateToolConsumableAsync(
            toolId,
            consumableId,
            originalRelationshipType,
            new ToolConsumable
            {
                ToolId = toolId,
                ConsumableId = consumableId,
                RelationshipType = toolConsumable.RelationshipType,
                Notes = ToNullIfWhiteSpace(toolConsumable.Notes)
            },
            cancellationToken);

        return saved is null
            ? WorkshopSaveResult<ToolConsumable>.Missing()
            : WorkshopSaveResult<ToolConsumable>.Success(saved);
    }

    public Task<int> CountRelatedConsumablesForToolAsync(
        int toolId,
        CancellationToken cancellationToken = default)
    {
        return _workshop.CountRelatedConsumablesForToolAsync(
            toolId,
            cancellationToken);
    }

    public Task<int> CountRelatedToolsForConsumableAsync(
        int consumableId,
        CancellationToken cancellationToken = default)
    {
        return _workshop.CountRelatedToolsForConsumableAsync(
            consumableId,
            cancellationToken);
    }

    private async Task<ValidationResult> ValidateToolAsync(
        Tool tool,
        CancellationToken cancellationToken)
    {
        var errors = new List<ValidationError>();

        ValidateRequiredName(tool.Name, nameof(tool.Name), "Tool name", errors);
        ValidateOptionalLength(
            tool.ProductCode,
            MaxProductCodeLength,
            nameof(tool.ProductCode),
            "Product code",
            errors);
        ValidateOptionalLength(
            tool.Description,
            MaxDescriptionLength,
            nameof(tool.Description),
            "Description",
            errors);
        ValidateOptionalLength(
            tool.SerialNumber,
            MaxSerialNumberLength,
            nameof(tool.SerialNumber),
            "Serial number",
            errors);
        ValidateOptionalLength(
            tool.Notes,
            MaxNotesLength,
            nameof(tool.Notes),
            "Notes",
            errors);
        ValidateUrl(tool.ProductUrl, nameof(tool.ProductUrl), errors);

        if (tool.Quantity < 1)
        {
            errors.Add(new ValidationError(
                nameof(tool.Quantity),
                "Quantity must be at least 1."));
        }

        if (!Enum.IsDefined(tool.Status))
        {
            errors.Add(new ValidationError(nameof(tool.Status), "Tool status is not valid."));
        }

        if (!Enum.IsDefined(tool.Condition))
        {
            errors.Add(new ValidationError(
                nameof(tool.Condition),
                "Tool condition is not valid."));
        }

        if (tool.PurchaseDate.HasValue
            && tool.WarrantyExpirationDate < tool.PurchaseDate)
        {
            errors.Add(new ValidationError(
                nameof(tool.WarrantyExpirationDate),
                "Warranty expiration date cannot be earlier than purchase date."));
        }

        ValidateCost(tool, errors);

        await ValidateRequiredLookupAsync(
            _toolCategories,
            tool.ToolCategoryId,
            nameof(tool.ToolCategoryId),
            "Tool category is required.",
            errors,
            cancellationToken);
        await ValidateOptionalLookupAsync(
            _manufacturers,
            tool.ManufacturerId,
            nameof(tool.ManufacturerId),
            errors,
            cancellationToken);
        await ValidateOptionalLookupAsync(
            _sellers,
            tool.SellerId,
            nameof(tool.SellerId),
            errors,
            cancellationToken);
        await ValidateOptionalLookupAsync(
            _storageLocations,
            tool.StorageLocationId,
            nameof(tool.StorageLocationId),
            errors,
            cancellationToken);

        return ToValidationResult(errors);
    }

    private async Task<ValidationResult> ValidateMaintenanceRecordAsync(
        ToolMaintenanceRecord maintenanceRecord,
        CancellationToken cancellationToken)
    {
        var errors = new List<ValidationError>();

        if (maintenanceRecord.ToolId <= 0
            || !await _workshop.ToolExistsAsync(
                maintenanceRecord.ToolId,
                cancellationToken))
        {
            errors.Add(new ValidationError(
                nameof(maintenanceRecord.ToolId),
                "Selected tool was not found."));
        }

        if (maintenanceRecord.MaintenanceDate == default)
        {
            errors.Add(new ValidationError(
                nameof(maintenanceRecord.MaintenanceDate),
                "Maintenance date is required."));
        }

        if (!Enum.IsDefined(maintenanceRecord.MaintenanceType))
        {
            errors.Add(new ValidationError(
                nameof(maintenanceRecord.MaintenanceType),
                "Maintenance type is not valid."));
        }

        if (string.IsNullOrWhiteSpace(maintenanceRecord.Description))
        {
            errors.Add(new ValidationError(
                nameof(maintenanceRecord.Description),
                "Description is required."));
        }
        else if (maintenanceRecord.Description.Trim().Length > MaxDescriptionLength)
        {
            errors.Add(new ValidationError(
                nameof(maintenanceRecord.Description),
                $"Description must be {MaxDescriptionLength} characters or fewer."));
        }

        ValidateOptionalLength(
            maintenanceRecord.PartsReplaced,
            MaxDescriptionLength,
            nameof(maintenanceRecord.PartsReplaced),
            "Parts replaced",
            errors);
        ValidateOptionalLength(
            maintenanceRecord.PerformedBy,
            MaxPerformedByLength,
            nameof(maintenanceRecord.PerformedBy),
            "Performed by",
            errors);
        ValidateOptionalLength(
            maintenanceRecord.Notes,
            MaxNotesLength,
            nameof(maintenanceRecord.Notes),
            "Notes",
            errors);

        if (maintenanceRecord.NextMaintenanceDate.HasValue
            && maintenanceRecord.MaintenanceDate != default
            && maintenanceRecord.NextMaintenanceDate < maintenanceRecord.MaintenanceDate)
        {
            errors.Add(new ValidationError(
                nameof(maintenanceRecord.NextMaintenanceDate),
                "Next maintenance date cannot be earlier than maintenance date."));
        }

        ValidateCost(maintenanceRecord, errors);

        return ToValidationResult(errors);
    }

    private async Task<ValidationResult> ValidateConsumableAsync(
        Consumable consumable,
        CancellationToken cancellationToken)
    {
        var errors = new List<ValidationError>();

        ValidateRequiredName(consumable.Name, nameof(consumable.Name), "Consumable name", errors);
        ValidateOptionalLength(
            consumable.ProductCode,
            MaxProductCodeLength,
            nameof(consumable.ProductCode),
            "Product code",
            errors);
        ValidateOptionalLength(
            consumable.Description,
            MaxDescriptionLength,
            nameof(consumable.Description),
            "Description",
            errors);
        ValidateOptionalLength(
            consumable.Notes,
            MaxNotesLength,
            nameof(consumable.Notes),
            "Notes",
            errors);
        ValidateUrl(consumable.ProductUrl, nameof(consumable.ProductUrl), errors);

        if (!Enum.IsDefined(consumable.TrackingMode))
        {
            errors.Add(new ValidationError(
                nameof(consumable.TrackingMode),
                "Tracking mode is not valid."));
        }
        else if (consumable.TrackingMode == ConsumableTrackingMode.ExactQuantity)
        {
            ValidateExactQuantity(consumable, errors);
        }
        else if (consumable.TrackingMode == ConsumableTrackingMode.ApproximateLevel
            && !consumable.ApproximateLevel.HasValue)
        {
            errors.Add(new ValidationError(
                nameof(consumable.ApproximateLevel),
                "Approximate level is required for approximate-level tracking."));
        }

        if (consumable.QuantityUnit.HasValue
            && !Enum.IsDefined(consumable.QuantityUnit.Value))
        {
            errors.Add(new ValidationError(
                nameof(consumable.QuantityUnit),
                "Quantity unit is not valid."));
        }

        if (consumable.ApproximateLevel.HasValue
            && !Enum.IsDefined(consumable.ApproximateLevel.Value))
        {
            errors.Add(new ValidationError(
                nameof(consumable.ApproximateLevel),
                "Approximate level is not valid."));
        }

        if (consumable.PackageSize < 0)
        {
            errors.Add(new ValidationError(
                nameof(consumable.PackageSize),
                "Package size cannot be negative."));
        }

        if (consumable.ExpirationDate.HasValue
            && consumable.PurchaseDate.HasValue
            && consumable.ExpirationDate < consumable.PurchaseDate)
        {
            errors.Add(new ValidationError(
                nameof(consumable.ExpirationDate),
                "Expiration date cannot be earlier than purchase date."));
        }

        if (consumable.ExpirationDate.HasValue
            && consumable.OpenedDate.HasValue
            && consumable.ExpirationDate < consumable.OpenedDate)
        {
            errors.Add(new ValidationError(
                nameof(consumable.ExpirationDate),
                "Expiration date cannot be earlier than opened date."));
        }

        ValidateCost(consumable, errors);

        await ValidateRequiredLookupAsync(
            _consumableCategories,
            consumable.ConsumableCategoryId,
            nameof(consumable.ConsumableCategoryId),
            "Consumable category is required.",
            errors,
            cancellationToken);
        await ValidateOptionalLookupAsync(
            _manufacturers,
            consumable.ManufacturerId,
            nameof(consumable.ManufacturerId),
            errors,
            cancellationToken);
        await ValidateOptionalLookupAsync(
            _sellers,
            consumable.SellerId,
            nameof(consumable.SellerId),
            errors,
            cancellationToken);
        await ValidateOptionalLookupAsync(
            _storageLocations,
            consumable.StorageLocationId,
            nameof(consumable.StorageLocationId),
            errors,
            cancellationToken);

        return ToValidationResult(errors);
    }

    private static void ValidateExactQuantity(
        Consumable consumable,
        ICollection<ValidationError> errors)
    {
        if (!consumable.CurrentQuantity.HasValue)
        {
            errors.Add(new ValidationError(
                nameof(consumable.CurrentQuantity),
                "Current quantity is required for exact-quantity tracking."));
        }
        else if (consumable.CurrentQuantity < 0)
        {
            errors.Add(new ValidationError(
                nameof(consumable.CurrentQuantity),
                "Current quantity cannot be negative."));
        }

        if (!consumable.QuantityUnit.HasValue)
        {
            errors.Add(new ValidationError(
                nameof(consumable.QuantityUnit),
                "Quantity unit is required for exact-quantity tracking."));
        }

        if (consumable.MinimumQuantity < 0)
        {
            errors.Add(new ValidationError(
                nameof(consumable.MinimumQuantity),
                "Minimum quantity cannot be negative."));
        }

        if (consumable.TargetQuantity < 0)
        {
            errors.Add(new ValidationError(
                nameof(consumable.TargetQuantity),
                "Target quantity cannot be negative."));
        }

        if (consumable.MinimumQuantity.HasValue
            && consumable.TargetQuantity.HasValue
            && consumable.TargetQuantity < consumable.MinimumQuantity)
        {
            errors.Add(new ValidationError(
                nameof(consumable.TargetQuantity),
                "Target quantity cannot be less than minimum quantity."));
        }
    }

    private static async Task ValidateRequiredLookupAsync<TLookup>(
        ILookupStore<TLookup> store,
        int id,
        string field,
        string requiredMessage,
        ICollection<ValidationError> errors,
        CancellationToken cancellationToken)
        where TLookup : LookupEntity
    {
        if (id <= 0)
        {
            errors.Add(new ValidationError(field, requiredMessage));
            return;
        }

        if (await store.GetByIdAsync(id, cancellationToken) is null)
        {
            errors.Add(new ValidationError(field, "Selected value was not found."));
        }
    }

    private static async Task ValidateOptionalLookupAsync<TLookup>(
        ILookupStore<TLookup> store,
        int? id,
        string field,
        ICollection<ValidationError> errors,
        CancellationToken cancellationToken)
        where TLookup : LookupEntity
    {
        if (!id.HasValue)
        {
            return;
        }

        if (id.Value <= 0
            || await store.GetByIdAsync(id.Value, cancellationToken) is null)
        {
            errors.Add(new ValidationError(field, "Selected value was not found."));
        }
    }

    private static void ValidateRequiredName(
        string name,
        string field,
        string displayName,
        ICollection<ValidationError> errors)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add(new ValidationError(field, $"{displayName} is required."));
        }
        else if (name.Trim().Length > MaxNameLength)
        {
            errors.Add(new ValidationError(
                field,
                $"{displayName} must be {MaxNameLength} characters or fewer."));
        }
    }

    private static void ValidateOptionalLength(
        string? value,
        int maxLength,
        string field,
        string displayName,
        ICollection<ValidationError> errors)
    {
        if (value?.Trim().Length > maxLength)
        {
            errors.Add(new ValidationError(
                field,
                $"{displayName} must be {maxLength} characters or fewer."));
        }
    }

    private static void ValidateUrl(
        string? value,
        string field,
        ICollection<ValidationError> errors)
    {
        if (value?.Trim().Length > MaxUrlLength)
        {
            errors.Add(new ValidationError(
                field,
                $"Product URL must be {MaxUrlLength} characters or fewer."));
        }
        else if (!string.IsNullOrWhiteSpace(value)
            && (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
                || uri.Scheme is not ("http" or "https")))
        {
            errors.Add(new ValidationError(
                field,
                "Product URL must be a valid HTTP or HTTPS URL."));
        }
    }

    private static void ValidateCost(
        Tool tool,
        ICollection<ValidationError> errors)
    {
        ValidateCost(
            tool.OriginalCostAmount,
            tool.OriginalCostCurrency,
            tool.CostUsd,
            tool.CostEur,
            tool.CostLocal,
            tool.LocalCurrencyCode,
            errors);
    }

    private static void ValidateCost(
        ToolMaintenanceRecord maintenanceRecord,
        ICollection<ValidationError> errors)
    {
        ValidateCost(
            maintenanceRecord.OriginalCostAmount,
            maintenanceRecord.OriginalCostCurrency,
            maintenanceRecord.CostUsd,
            maintenanceRecord.CostEur,
            maintenanceRecord.CostLocal,
            maintenanceRecord.LocalCurrencyCode,
            errors);
    }

    private static void ValidateCost(
        Consumable consumable,
        ICollection<ValidationError> errors)
    {
        ValidateCost(
            consumable.OriginalCostAmount,
            consumable.OriginalCostCurrency,
            consumable.CostUsd,
            consumable.CostEur,
            consumable.CostLocal,
            consumable.LocalCurrencyCode,
            errors);
    }

    private static void ValidateCost(
        decimal? originalCostAmount,
        CurrencyCode? originalCostCurrency,
        decimal? costUsd,
        decimal? costEur,
        decimal? costLocal,
        string? localCurrencyCode,
        ICollection<ValidationError> errors)
    {
        AddNonNegativeError(errors, originalCostAmount, "OriginalCostAmount");
        AddNonNegativeError(errors, costUsd, "CostUsd");
        AddNonNegativeError(errors, costEur, "CostEur");
        AddNonNegativeError(errors, costLocal, "CostLocal");

        if (originalCostAmount.HasValue && !originalCostCurrency.HasValue)
        {
            errors.Add(new ValidationError(
                "OriginalCostCurrency",
                "Original cost currency is required when original cost amount is entered."));
        }

        if (costLocal.HasValue && string.IsNullOrWhiteSpace(localCurrencyCode))
        {
            errors.Add(new ValidationError(
                "LocalCurrencyCode",
                "Local currency code is required when local cost is entered."));
        }
        else if (!string.IsNullOrWhiteSpace(localCurrencyCode)
            && !CurrencyCode.TryCreate(localCurrencyCode, out _))
        {
            errors.Add(new ValidationError(
                "LocalCurrencyCode",
                "Local currency code must be a three-letter ISO 4217 currency code."));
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

    private Tool CreateTool(Tool source)
    {
        return new Tool
        {
            Name = source.Name.Trim(),
            ManufacturerId = source.ManufacturerId,
            ProductCode = ToNullIfWhiteSpace(source.ProductCode),
            ToolCategoryId = source.ToolCategoryId,
            Description = ToNullIfWhiteSpace(source.Description),
            Quantity = source.Quantity,
            Status = source.Status,
            Condition = source.Condition,
            StorageLocationId = source.StorageLocationId,
            PurchaseDate = source.PurchaseDate,
            SellerId = source.SellerId,
            OriginalCostAmount = source.OriginalCostAmount,
            OriginalCostCurrency = source.OriginalCostCurrency,
            CostUsd = source.CostUsd,
            CostEur = source.CostEur,
            CostLocal = source.CostLocal,
            LocalCurrencyCode = GetLocalCurrencyCode(source.LocalCurrencyCode),
            ExchangeRateUpdatedAt = source.ExchangeRateUpdatedAt,
            ProductUrl = ToNullIfWhiteSpace(source.ProductUrl),
            SerialNumber = ToNullIfWhiteSpace(source.SerialNumber),
            WarrantyExpirationDate = source.WarrantyExpirationDate,
            IsFavorite = source.IsFavorite,
            IsMaintenanceTrackingEnabled = source.IsMaintenanceTrackingEnabled,
            Notes = ToNullIfWhiteSpace(source.Notes)
        };
    }

    private ToolMaintenanceRecord CreateMaintenanceRecord(
        ToolMaintenanceRecord source)
    {
        return new ToolMaintenanceRecord
        {
            ToolId = source.ToolId,
            MaintenanceDate = source.MaintenanceDate,
            MaintenanceType = source.MaintenanceType,
            Description = source.Description.Trim(),
            PartsReplaced = ToNullIfWhiteSpace(source.PartsReplaced),
            OriginalCostAmount = source.OriginalCostAmount,
            OriginalCostCurrency = source.OriginalCostCurrency,
            CostUsd = source.CostUsd,
            CostEur = source.CostEur,
            CostLocal = source.CostLocal,
            LocalCurrencyCode = GetLocalCurrencyCode(source.LocalCurrencyCode),
            ExchangeRateUpdatedAt = source.ExchangeRateUpdatedAt,
            PerformedBy = ToNullIfWhiteSpace(source.PerformedBy),
            NextMaintenanceDate = source.NextMaintenanceDate,
            Notes = ToNullIfWhiteSpace(source.Notes)
        };
    }

    private Consumable CreateConsumable(Consumable source)
    {
        return new Consumable
        {
            Name = source.Name.Trim(),
            ManufacturerId = source.ManufacturerId,
            ProductCode = ToNullIfWhiteSpace(source.ProductCode),
            ConsumableCategoryId = source.ConsumableCategoryId,
            Description = ToNullIfWhiteSpace(source.Description),
            TrackingMode = source.TrackingMode,
            CurrentQuantity = source.CurrentQuantity,
            QuantityUnit = source.QuantityUnit,
            ApproximateLevel = source.ApproximateLevel,
            MinimumQuantity = source.MinimumQuantity,
            TargetQuantity = source.TargetQuantity,
            PackageSize = source.PackageSize,
            StorageLocationId = source.StorageLocationId,
            SellerId = source.SellerId,
            OriginalCostAmount = source.OriginalCostAmount,
            OriginalCostCurrency = source.OriginalCostCurrency,
            CostUsd = source.CostUsd,
            CostEur = source.CostEur,
            CostLocal = source.CostLocal,
            LocalCurrencyCode = GetLocalCurrencyCode(source.LocalCurrencyCode),
            ExchangeRateUpdatedAt = source.ExchangeRateUpdatedAt,
            ProductUrl = ToNullIfWhiteSpace(source.ProductUrl),
            PurchaseDate = source.PurchaseDate,
            OpenedDate = source.OpenedDate,
            ExpirationDate = source.ExpirationDate,
            Notes = ToNullIfWhiteSpace(source.Notes)
        };
    }

    private static string? GetLocalCurrencyCode(string? localCurrencyCode)
    {
        if (CurrencyCode.TryCreate(localCurrencyCode, out var parsedLocalCurrencyCode))
        {
            return parsedLocalCurrencyCode.Value;
        }

        return null;
    }

    private DateOnly GetLocalToday()
    {
        return DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
    }

    private static WorkshopSaveResult<Consumable> InvalidConsumableQuickAction(
        string field,
        string message)
    {
        return WorkshopSaveResult<Consumable>.Invalid(
            ValidationResult.FromErrors(
            [
                new ValidationError(field, message)
            ]));
    }

    private static ToolConsumableRelationshipDto WithCalculatedStockState(
        ToolConsumableRelationshipDto relationship)
    {
        return relationship with
        {
            StockState = ConsumableStockStateCalculator.Calculate(
                CreateStockStateConsumable(
                    relationship.ConsumableTrackingMode,
                    relationship.CurrentQuantity,
                    relationship.MinimumQuantity,
                    relationship.ApproximateLevel))
        };
    }

    private static ConsumableRelationshipCandidateDto WithCalculatedStockState(
        ConsumableRelationshipCandidateDto candidate)
    {
        return candidate with
        {
            StockState = ConsumableStockStateCalculator.Calculate(
                CreateStockStateConsumable(
                    candidate.TrackingMode,
                    candidate.CurrentQuantity,
                    candidate.MinimumQuantity,
                    candidate.ApproximateLevel))
        };
    }

    private static Consumable CreateStockStateConsumable(
        ConsumableTrackingMode trackingMode,
        decimal? currentQuantity,
        decimal? minimumQuantity,
        ConsumableApproximateLevel? approximateLevel)
    {
        return new Consumable
        {
            TrackingMode = trackingMode,
            CurrentQuantity = currentQuantity,
            MinimumQuantity = minimumQuantity,
            ApproximateLevel = approximateLevel
        };
    }

    private static ValidationResult ToValidationResult(
        IReadOnlyCollection<ValidationError> errors)
    {
        return errors.Count == 0
            ? ValidationResult.Valid
            : ValidationResult.FromErrors(errors);
    }

    private static string? ToNullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
