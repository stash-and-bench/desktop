using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.Workshop;

namespace ModelKitManager.Tests.Workshop;

public sealed class WorkshopServiceValidationTests
{
    [Theory]
    [InlineData(false, null, ToolMaintenanceState.NotTracked)]
    [InlineData(false, "2026-07-29", ToolMaintenanceState.NotTracked)]
    [InlineData(true, null, ToolMaintenanceState.NoSchedule)]
    [InlineData(true, "2026-07-28", ToolMaintenanceState.Overdue)]
    [InlineData(true, "2026-07-29", ToolMaintenanceState.DueToday)]
    [InlineData(true, "2026-07-30", ToolMaintenanceState.Upcoming)]
    public void MaintenanceSummary_UsesTrackingAndNextDate(
        bool trackingEnabled,
        string? nextDateText,
        ToolMaintenanceState expected)
    {
        DateOnly? nextDate = nextDateText is null
            ? null
            : DateOnly.Parse(nextDateText);

        var actual = ToolMaintenanceSummaryCalculator.Calculate(
            trackingEnabled,
            nextDate,
            new DateOnly(2026, 7, 29));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task DeleteToolCategory_ReturnsReferencedWithoutDeletingCategory()
    {
        var categories = new FakeLookupStore<ToolCategory>(
        [
            new ToolCategory { Id = 1, Name = "Cutting" }
        ]);
        var service = new WorkshopLookupService(
            categories,
            new FakeLookupStore<ConsumableCategory>(),
            new FakeLookupStore<StorageLocation>(),
            new FakeWorkshopStore { ReferencedCategory = true });

        var result = await service.DeleteAsync(WorkshopLookupType.ToolCategory, 1);

        Assert.Equal(DeleteWorkshopLookupResult.Referenced, result);
        Assert.NotNull(await categories.GetByIdAsync(1));
    }

    [Fact]
    public async Task DeleteConsumableCategory_ReturnsReferencedWithoutDeletingCategory()
    {
        var categories = new FakeLookupStore<ConsumableCategory>(
        [
            new ConsumableCategory { Id = 1, Name = "Blades" }
        ]);
        var service = new WorkshopLookupService(
            new FakeLookupStore<ToolCategory>(),
            categories,
            new FakeLookupStore<StorageLocation>(),
            new FakeWorkshopStore
            {
                ReferencedConsumableCategory = true
            });

        var result = await service.DeleteAsync(
            WorkshopLookupType.ConsumableCategory,
            1);

        Assert.Equal(DeleteWorkshopLookupResult.Referenced, result);
        Assert.NotNull(await categories.GetByIdAsync(1));
    }

    [Fact]
    public async Task WorkshopLookup_TrimsValuesAndRejectsCaseInsensitiveDuplicateNames()
    {
        var toolCategories = new FakeLookupStore<ToolCategory>(
        [
            new ToolCategory
            {
                Id = 1,
                Name = "Painting"
            }
        ]);
        var service = new WorkshopLookupService(
            toolCategories,
            new FakeLookupStore<ConsumableCategory>(),
            new FakeLookupStore<StorageLocation>(),
            new FakeWorkshopStore());

        var duplicate = await service.CreateAsync(
            WorkshopLookupType.ToolCategory,
            new WorkshopLookupSaveDto
            {
                Name = " painting "
            });
        var created = await service.CreateAsync(
            WorkshopLookupType.ToolCategory,
            new WorkshopLookupSaveDto
            {
                Name = " Cutting ",
                Description = " Knives and cutters ",
                SortOrder = 10
            });

        Assert.False(duplicate.IsSuccess);
        AssertFields(duplicate, nameof(WorkshopLookupSaveDto.Name));
        Assert.True(created.IsSuccess);
        Assert.Equal("Cutting", created.Value!.Name);
        Assert.Equal("Knives and cutters", created.Value.Description);
        Assert.Equal(10, created.Value.SortOrder);
    }

    [Fact]
    public async Task CreateTool_RejectsInvalidRequiredFieldsUrlAndWarrantyDates()
    {
        var service = CreateService();
        var tool = new Tool
        {
            Name = " ",
            ToolCategoryId = 0,
            Quantity = 0,
            Status = (ToolStatus)999,
            Condition = (ToolCondition)999,
            ProductUrl = "file:///workshop/tool",
            PurchaseDate = new DateOnly(2026, 4, 10),
            WarrantyExpirationDate = new DateOnly(2026, 4, 9)
        };

        var result = await service.CreateToolAsync(tool);

        Assert.False(result.IsSuccess);
        AssertFields(
            result,
            nameof(Tool.Name),
            nameof(Tool.ToolCategoryId),
            nameof(Tool.Quantity),
            nameof(Tool.Status),
            nameof(Tool.Condition),
            nameof(Tool.ProductUrl),
            nameof(Tool.WarrantyExpirationDate));
    }

    [Fact]
    public async Task CreateMaintenanceRecord_RejectsMissingRequiredValuesDatesAndNegativeCost()
    {
        var service = CreateService();
        var record = new ToolMaintenanceRecord
        {
            ToolId = 99,
            MaintenanceType = (MaintenanceType)999,
            Description = " ",
            NextMaintenanceDate = new DateOnly(2026, 1, 1),
            OriginalCostAmount = -1
        };

        var result = await service.CreateMaintenanceRecordAsync(record);

        Assert.False(result.IsSuccess);
        AssertFields(
            result,
            nameof(ToolMaintenanceRecord.ToolId),
            nameof(ToolMaintenanceRecord.MaintenanceDate),
            nameof(ToolMaintenanceRecord.MaintenanceType),
            nameof(ToolMaintenanceRecord.Description),
            nameof(ToolMaintenanceRecord.OriginalCostAmount));
    }

    [Fact]
    public async Task CreateMaintenanceRecord_RejectsNextDateBeforeMaintenanceDate()
    {
        var service = CreateService();
        var record = new ToolMaintenanceRecord
        {
            ToolId = 1,
            MaintenanceDate = new DateOnly(2026, 2, 2),
            MaintenanceType = MaintenanceType.Inspection,
            Description = "Inspected",
            NextMaintenanceDate = new DateOnly(2026, 2, 1)
        };

        var result = await service.CreateMaintenanceRecordAsync(record);

        AssertFields(result, nameof(ToolMaintenanceRecord.NextMaintenanceDate));
    }

    [Fact]
    public async Task ExactQuantity_RequiresQuantityAndUnit()
    {
        var service = CreateService();
        var consumable = ValidConsumable();
        consumable.TrackingMode = ConsumableTrackingMode.ExactQuantity;

        var result = await service.CreateConsumableAsync(consumable);

        Assert.False(result.IsSuccess);
        AssertFields(
            result,
            nameof(Consumable.CurrentQuantity),
            nameof(Consumable.QuantityUnit));
    }

    [Fact]
    public async Task ApproximateLevel_RequiresLevelButIgnoresExactFieldsForStockState()
    {
        var service = CreateService();
        var consumable = ValidConsumable();
        consumable.TrackingMode = ConsumableTrackingMode.ApproximateLevel;
        consumable.CurrentQuantity = -5;
        consumable.MinimumQuantity = 100;
        consumable.TargetQuantity = 1;

        var invalid = await service.CreateConsumableAsync(consumable);

        AssertFields(invalid, nameof(Consumable.ApproximateLevel));
        Assert.DoesNotContain(
            invalid.Validation.Errors,
            error => error.Field is nameof(Consumable.CurrentQuantity)
                or nameof(Consumable.MinimumQuantity)
                or nameof(Consumable.TargetQuantity));

        consumable.ApproximateLevel = ConsumableApproximateLevel.High;
        Assert.Equal(
            ConsumableStockState.InStock,
            ConsumableStockStateCalculator.Calculate(consumable));
    }

    [Fact]
    public async Task NotTracked_AllowsQuantityValuesAndAlwaysReturnsNotTrackedStockState()
    {
        var service = CreateService();
        var consumable = ValidConsumable();
        consumable.TrackingMode = ConsumableTrackingMode.NotTracked;
        consumable.CurrentQuantity = -10;
        consumable.MinimumQuantity = 20;
        consumable.TargetQuantity = 1;
        consumable.ApproximateLevel = ConsumableApproximateLevel.Empty;

        var result = await service.CreateConsumableAsync(consumable);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ConsumableStockState.NotTracked,
            ConsumableStockStateCalculator.Calculate(consumable));
    }

    [Theory]
    [InlineData(-1, 5, nameof(Consumable.MinimumQuantity))]
    [InlineData(1, -1, nameof(Consumable.TargetQuantity))]
    [InlineData(5, 4, nameof(Consumable.TargetQuantity))]
    public async Task ExactQuantity_ValidatesMinimumAndTarget(
        decimal minimum,
        decimal target,
        string expectedField)
    {
        var service = CreateService();
        var consumable = ValidConsumable();
        consumable.TrackingMode = ConsumableTrackingMode.ExactQuantity;
        consumable.CurrentQuantity = 10;
        consumable.QuantityUnit = ConsumableQuantityUnit.Bottles;
        consumable.MinimumQuantity = minimum;
        consumable.TargetQuantity = target;

        var result = await service.CreateConsumableAsync(consumable);

        AssertFields(result, expectedField);
    }

    [Fact]
    public async Task AddToolConsumable_RejectsDuplicateRelationship()
    {
        var store = new FakeWorkshopStore
        {
            ExistingRelationship = true
        };
        var service = CreateService(store);

        var result = await service.AddToolConsumableAsync(
            new ToolConsumable
            {
                ToolId = 1,
                ConsumableId = 1,
                RelationshipType = ToolConsumableRelationshipType.Required
            });

        Assert.False(result.IsSuccess);
        Assert.Contains(
            result.Validation.Errors,
            error => error.Message.Contains("already linked", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(ToolConsumableRelationshipType.Required)]
    [InlineData(ToolConsumableRelationshipType.ReplacementPart)]
    [InlineData(ToolConsumableRelationshipType.Recommended)]
    [InlineData(ToolConsumableRelationshipType.Compatible)]
    public async Task AddToolConsumable_CreatesEveryRelationshipType(
        ToolConsumableRelationshipType relationshipType)
    {
        var store = new FakeWorkshopStore();
        var service = CreateService(store);

        var result = await service.AddToolConsumableAsync(
            new ToolConsumable
            {
                ToolId = 1,
                ConsumableId = 1,
                RelationshipType = relationshipType,
                Notes = "  Relationship note  "
            });

        Assert.True(result.IsSuccess);
        var saved = Assert.Single(store.Relationships);
        Assert.Equal(relationshipType, saved.RelationshipType);
        Assert.Equal("Relationship note", saved.Notes);
    }

    [Fact]
    public async Task AddToolConsumable_AllowsDifferentTypesForSamePair()
    {
        var store = new FakeWorkshopStore();
        var service = CreateService(store);

        var required = await service.AddToolConsumableAsync(
            new ToolConsumable
            {
                ToolId = 1,
                ConsumableId = 1,
                RelationshipType = ToolConsumableRelationshipType.Required
            });
        var compatible = await service.AddToolConsumableAsync(
            new ToolConsumable
            {
                ToolId = 1,
                ConsumableId = 1,
                RelationshipType = ToolConsumableRelationshipType.Compatible
            });

        Assert.True(required.IsSuccess);
        Assert.True(compatible.IsSuccess);
        Assert.Equal(2, store.Relationships.Count);
    }

    [Fact]
    public async Task UpdateToolConsumable_ChangesTypeAndNotes()
    {
        var store = new FakeWorkshopStore();
        store.Relationships.Add(
            new ToolConsumable
            {
                ToolId = 1,
                ConsumableId = 1,
                RelationshipType = ToolConsumableRelationshipType.Compatible,
                Notes = "Old"
            });
        var service = CreateService(store);

        var notesOnly = await service.UpdateToolConsumableAsync(
            1,
            1,
            ToolConsumableRelationshipType.Compatible,
            new ToolConsumable
            {
                ToolId = 1,
                ConsumableId = 1,
                RelationshipType =
                    ToolConsumableRelationshipType.Compatible,
                Notes = "Updated note"
            });
        var result = await service.UpdateToolConsumableAsync(
            1,
            1,
            ToolConsumableRelationshipType.Compatible,
            new ToolConsumable
            {
                ToolId = 1,
                ConsumableId = 1,
                RelationshipType = ToolConsumableRelationshipType.Required,
                Notes = "  New note  "
            });

        Assert.True(notesOnly.IsSuccess);
        Assert.True(result.IsSuccess);
        var saved = Assert.Single(store.Relationships);
        Assert.Equal(
            ToolConsumableRelationshipType.Required,
            saved.RelationshipType);
        Assert.Equal("New note", saved.Notes);
    }

    [Fact]
    public async Task UpdateToolConsumable_RejectsDuplicateTargetType()
    {
        var store = new FakeWorkshopStore();
        store.Relationships.AddRange(
        [
            new ToolConsumable
            {
                ToolId = 1,
                ConsumableId = 1,
                RelationshipType = ToolConsumableRelationshipType.Compatible
            },
            new ToolConsumable
            {
                ToolId = 1,
                ConsumableId = 1,
                RelationshipType = ToolConsumableRelationshipType.Required
            }
        ]);
        var service = CreateService(store);

        var result = await service.UpdateToolConsumableAsync(
            1,
            1,
            ToolConsumableRelationshipType.Compatible,
            new ToolConsumable
            {
                ToolId = 1,
                ConsumableId = 1,
                RelationshipType = ToolConsumableRelationshipType.Required
            });

        Assert.False(result.IsSuccess);
        Assert.Contains(
            result.Validation.Errors,
            error => error.Message.Contains(
                "already linked",
                StringComparison.Ordinal));
        Assert.Equal(2, store.Relationships.Count);
    }

    [Fact]
    public async Task RelationshipProjectionAndCandidates_CalculateStockState()
    {
        var projected = CreateRelationshipDto(
            ToolConsumableRelationshipType.Required,
            ConsumableTrackingMode.ExactQuantity,
            currentQuantity: 1,
            minimumQuantity: 2,
            ConsumableApproximateLevel.Unknown);
        var candidate = new ConsumableRelationshipCandidateDto(
            1,
            "Filter",
            null,
            "F-1",
            ConsumableTrackingMode.ApproximateLevel,
            null,
            null,
            ConsumableApproximateLevel.Empty,
            null,
            ConsumableStockState.Unknown,
            "Drawer");
        var store = new FakeWorkshopStore
        {
            ProjectedRelationships = [projected],
            ConsumableCandidates = [candidate]
        };
        var service = CreateService(store);

        var required = Assert.Single(
            await service.ListToolConsumableRelationshipsForToolAsync(1));
        var searchResult = Assert.Single(
            await service.SearchConsumableRelationshipCandidatesAsync(
                1,
                ToolConsumableRelationshipType.Required,
                "filter"));

        Assert.Equal(ConsumableStockState.LowStock, required.StockState);
        Assert.Equal(ConsumableStockState.OutOfStock, searchResult.StockState);
        Assert.Equal(50, store.LastCandidateMaximumResults);
    }

    [Fact]
    public void ExactQuantity_AtMinimumIsInStock()
    {
        var consumable = ValidConsumable();
        consumable.TrackingMode = ConsumableTrackingMode.ExactQuantity;
        consumable.CurrentQuantity = 2;
        consumable.MinimumQuantity = 2;

        Assert.Equal(
            ConsumableStockState.InStock,
            ConsumableStockStateCalculator.Calculate(consumable));
    }

    [Theory]
    [InlineData(null, null, ConsumableStockState.Unknown)]
    [InlineData("-1", null, ConsumableStockState.Unknown)]
    [InlineData("0", null, ConsumableStockState.OutOfStock)]
    [InlineData("1", "2", ConsumableStockState.LowStock)]
    [InlineData("2", "2", ConsumableStockState.InStock)]
    [InlineData("1", null, ConsumableStockState.InStock)]
    public void ExactQuantity_CalculatesEveryStockState(
        string? currentText,
        string? minimumText,
        ConsumableStockState expected)
    {
        var consumable = ValidConsumable();
        consumable.TrackingMode = ConsumableTrackingMode.ExactQuantity;
        consumable.CurrentQuantity = ParseDecimal(currentText);
        consumable.MinimumQuantity = ParseDecimal(minimumText);

        Assert.Equal(expected, ConsumableStockStateCalculator.Calculate(consumable));
    }

    [Theory]
    [InlineData(ConsumableApproximateLevel.Empty, ConsumableStockState.OutOfStock)]
    [InlineData(ConsumableApproximateLevel.Low, ConsumableStockState.LowStock)]
    [InlineData(ConsumableApproximateLevel.Unknown, ConsumableStockState.Unknown)]
    [InlineData(ConsumableApproximateLevel.Full, ConsumableStockState.InStock)]
    [InlineData(ConsumableApproximateLevel.High, ConsumableStockState.InStock)]
    [InlineData(ConsumableApproximateLevel.Half, ConsumableStockState.InStock)]
    public void ApproximateLevel_CalculatesEveryStockState(
        ConsumableApproximateLevel level,
        ConsumableStockState expected)
    {
        var consumable = ValidConsumable();
        consumable.TrackingMode = ConsumableTrackingMode.ApproximateLevel;
        consumable.ApproximateLevel = level;

        Assert.Equal(expected, ConsumableStockStateCalculator.Calculate(consumable));
    }

    [Theory]
    [InlineData(null, ConsumableExpirationState.NoExpirationDate)]
    [InlineData("2026-07-28", ConsumableExpirationState.Expired)]
    [InlineData("2026-07-29", ConsumableExpirationState.ExpiringSoon)]
    [InlineData("2026-08-28", ConsumableExpirationState.ExpiringSoon)]
    [InlineData("2026-08-29", ConsumableExpirationState.Valid)]
    public void ExpirationState_UsesInclusiveThirtyDayBoundary(
        string? expirationText,
        ConsumableExpirationState expected)
    {
        var expiration = expirationText is null
            ? (DateOnly?)null
            : DateOnly.Parse(expirationText);

        Assert.Equal(
            expected,
            ConsumableExpirationStateCalculator.Calculate(
                expiration,
                new DateOnly(2026, 7, 29)));
    }

    [Fact]
    public async Task QuickQuantityActions_UseValidationAndNeverGoNegative()
    {
        var store = new FakeWorkshopStore
        {
            StoredConsumable = new Consumable
            {
                Id = 1,
                Name = "Blades",
                ConsumableCategoryId = 1,
                TrackingMode = ConsumableTrackingMode.ExactQuantity,
                CurrentQuantity = 1,
                QuantityUnit = ConsumableQuantityUnit.Packs
            }
        };
        var service = CreateService(store);

        var used = await service.AdjustConsumableQuantityAsync(1, -1);
        var rejected = await service.AdjustConsumableQuantityAsync(1, -1);
        var set = await service.SetConsumableQuantityAsync(1, 3.5m);

        Assert.True(used.IsSuccess);
        Assert.False(rejected.IsSuccess);
        AssertFields(rejected, nameof(Consumable.CurrentQuantity));
        Assert.True(set.IsSuccess);
        Assert.Equal(3.5m, store.StoredConsumable!.CurrentQuantity);
    }

    [Fact]
    public async Task QuickApproximateLevelAction_UsesValidatedStockUpdate()
    {
        var store = new FakeWorkshopStore
        {
            StoredConsumable = new Consumable
            {
                Id = 1,
                Name = "Sandpaper",
                ConsumableCategoryId = 1,
                TrackingMode = ConsumableTrackingMode.ApproximateLevel,
                ApproximateLevel = ConsumableApproximateLevel.High
            }
        };
        var service = CreateService(store);

        var result = await service.SetConsumableApproximateLevelAsync(
            1,
            ConsumableApproximateLevel.Low);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ConsumableApproximateLevel.Low,
            store.StoredConsumable!.ApproximateLevel);
    }

    private static WorkshopService CreateService(FakeWorkshopStore? store = null)
    {
        store ??= new FakeWorkshopStore();

        return new WorkshopService(
            store,
            new FakeLookupStore<Manufacturer>(),
            new FakeLookupStore<Seller>(),
            new FakeLookupStore<ToolCategory>(
            [
                new ToolCategory
                {
                    Id = 1,
                    Name = "Hand tools"
                }
            ]),
            new FakeLookupStore<ConsumableCategory>(
            [
                new ConsumableCategory
                {
                    Id = 1,
                    Name = "Paint"
                }
            ]),
            new FakeLookupStore<StorageLocation>(),
            new TestTimeProvider());
    }

    private static Consumable ValidConsumable()
    {
        return new Consumable
        {
            Name = "Primer",
            ConsumableCategoryId = 1
        };
    }

    private static decimal? ParseDecimal(string? value) =>
        value is null
            ? null
            : decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    private static ToolConsumableRelationshipDto CreateRelationshipDto(
        ToolConsumableRelationshipType relationshipType,
        ConsumableTrackingMode trackingMode,
        decimal? currentQuantity,
        decimal? minimumQuantity,
        ConsumableApproximateLevel? approximateLevel)
    {
        return new ToolConsumableRelationshipDto(
            1,
            "Airbrush",
            "Airbrushes",
            "Iwata",
            ToolStatus.InUse,
            1,
            "Filter",
            "Maker",
            "F-1",
            trackingMode,
            currentQuantity,
            ConsumableQuantityUnit.Pieces,
            approximateLevel,
            minimumQuantity,
            ConsumableStockState.Unknown,
            "Drawer",
            relationshipType,
            "Note",
            new TestTimeProvider().GetUtcNow());
    }

    private static void AssertFields<TValue>(
        WorkshopSaveResult<TValue> result,
        params string[] expectedFields)
        where TValue : class
    {
        foreach (var field in expectedFields)
        {
            Assert.Contains(result.Validation.Errors, error => error.Field == field);
        }
    }

    private sealed class FakeWorkshopStore : IWorkshopStore
    {
        public bool ExistingRelationship { get; init; }

        public bool ReferencedCategory { get; init; }

        public bool ReferencedConsumableCategory { get; init; }

        public Consumable? StoredConsumable { get; set; }

        public List<ToolConsumable> Relationships { get; } = [];

        public IReadOnlyList<ToolConsumableRelationshipDto>
            ProjectedRelationships
        { get; init; } = [];

        public IReadOnlyList<ConsumableRelationshipCandidateDto>
            ConsumableCandidates
        { get; init; } = [];

        public IReadOnlyList<ToolRelationshipCandidateDto>
            ToolCandidates
        { get; init; } = [];

        public int LastCandidateMaximumResults { get; private set; }

        public Task<IReadOnlyList<ToolListItemDto>> ListToolItemsAsync(
            ToolListQuery query,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ToolListItemDto>>([]);
        }

        public Task<ToolDetailsDto?> GetToolDetailsAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<ToolDetailsDto?>(null);
        }

        public Task<bool> ToolCategoryIsReferencedAsync(
            int categoryId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ReferencedCategory);
        }

        public Task<IReadOnlyList<Tool>> ListToolsAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Tool>>([]);
        }

        public Task<Tool?> GetToolAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<Tool?>(id == 1 ? new Tool { Id = 1 } : null);
        }

        public Task<bool> ToolExistsAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(id == 1);
        }

        public Task<Tool> AddToolAsync(
            Tool tool,
            CancellationToken cancellationToken = default)
        {
            tool.Id = 1;
            return Task.FromResult(tool);
        }

        public Task<bool> UpdateToolAsync(
            Tool tool,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(tool.Id == 1);
        }

        public Task<bool> DeleteToolAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(id == 1);
        }

        public Task<IReadOnlyList<ToolMaintenanceRecord>> ListMaintenanceRecordsAsync(
            int toolId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ToolMaintenanceRecord>>([]);
        }

        public Task<IReadOnlyList<ToolMaintenanceRecordDto>> ListMaintenanceHistoryAsync(
            int toolId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ToolMaintenanceRecordDto>>([]);
        }

        public Task<ToolMaintenanceRecordDto?> GetMaintenanceRecordDetailsAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<ToolMaintenanceRecordDto?>(null);
        }

        public Task<IReadOnlyList<MaintenanceDueItemDto>> ListMaintenanceDueItemsAsync(
            MaintenanceDueQuery query,
            DateOnly today,
            DateOnly upcomingWindowEnd,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<MaintenanceDueItemDto>>([]);
        }

        public Task<ToolMaintenanceRecord?> GetMaintenanceRecordAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<ToolMaintenanceRecord?>(null);
        }

        public Task<ToolMaintenanceRecord> AddMaintenanceRecordAsync(
            ToolMaintenanceRecord maintenanceRecord,
            CancellationToken cancellationToken = default)
        {
            maintenanceRecord.Id = 1;
            return Task.FromResult(maintenanceRecord);
        }

        public Task<bool> UpdateMaintenanceRecordAsync(
            ToolMaintenanceRecord maintenanceRecord,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(false);
        }

        public Task<bool> DeleteMaintenanceRecordAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(false);
        }

        public Task<IReadOnlyList<ConsumableListItemDto>> ListConsumableItemsAsync(
            ConsumableListQuery query,
            DateOnly today,
            DateOnly expiringSoonWindowEnd,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ConsumableListItemDto>>([]);
        }

        public Task<ConsumableDetailsDto?> GetConsumableDetailsAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<ConsumableDetailsDto?>(null);
        }

        public Task<bool> ConsumableCategoryIsReferencedAsync(
            int categoryId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ReferencedConsumableCategory);
        }

        public Task<IReadOnlyList<Consumable>> ListConsumablesAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Consumable>>([]);
        }

        public Task<Consumable?> GetConsumableAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<Consumable?>(
                id == 1
                    ? StoredConsumable ?? new Consumable { Id = 1 }
                    : null);
        }

        public Task<bool> ConsumableExistsAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(id == 1);
        }

        public Task<Consumable> AddConsumableAsync(
            Consumable consumable,
            CancellationToken cancellationToken = default)
        {
            consumable.Id = 1;
            StoredConsumable = consumable;
            return Task.FromResult(consumable);
        }

        public Task<bool> UpdateConsumableAsync(
            Consumable consumable,
            CancellationToken cancellationToken = default)
        {
            if (consumable.Id != 1)
            {
                return Task.FromResult(false);
            }

            StoredConsumable = consumable;
            return Task.FromResult(true);
        }

        public Task<bool> TryUpdateConsumableStockAsync(
            Consumable expected,
            Consumable updated,
            CancellationToken cancellationToken = default)
        {
            return UpdateConsumableAsync(updated, cancellationToken);
        }

        public Task<bool> DeleteConsumableAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(id == 1);
        }

        public Task<IReadOnlyList<ToolConsumable>> ListToolConsumablesAsync(
            int toolId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ToolConsumable>>([]);
        }

        public Task<bool> ToolConsumableExistsAsync(
            int toolId,
            int consumableId,
            ToolConsumableRelationshipType relationshipType,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                ExistingRelationship
                || Relationships.Any(relationship =>
                    relationship.ToolId == toolId
                    && relationship.ConsumableId == consumableId
                    && relationship.RelationshipType == relationshipType));
        }

        public Task<ToolConsumable> AddToolConsumableAsync(
            ToolConsumable toolConsumable,
            CancellationToken cancellationToken = default)
        {
            Relationships.Add(toolConsumable);
            return Task.FromResult(toolConsumable);
        }

        public Task<bool> DeleteToolConsumableAsync(
            int toolId,
            int consumableId,
            ToolConsumableRelationshipType relationshipType,
            CancellationToken cancellationToken = default)
        {
            var relationship = Relationships.FirstOrDefault(candidate =>
                candidate.ToolId == toolId
                && candidate.ConsumableId == consumableId
                && candidate.RelationshipType == relationshipType);
            if (relationship is null)
            {
                return Task.FromResult(false);
            }

            Relationships.Remove(relationship);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<ToolConsumableRelationshipDto>>
            ListToolConsumableRelationshipsForToolAsync(
                int toolId,
                CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ProjectedRelationships);
        }

        public Task<IReadOnlyList<ToolConsumableRelationshipDto>>
            ListToolConsumableRelationshipsForConsumableAsync(
                int consumableId,
                CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ProjectedRelationships);
        }

        public Task<IReadOnlyList<ConsumableRelationshipCandidateDto>>
            SearchConsumableRelationshipCandidatesAsync(
                int toolId,
                ToolConsumableRelationshipType relationshipType,
                string? searchText,
                int maximumResults,
                CancellationToken cancellationToken = default)
        {
            LastCandidateMaximumResults = maximumResults;
            return Task.FromResult(ConsumableCandidates);
        }

        public Task<IReadOnlyList<ToolRelationshipCandidateDto>>
            SearchToolRelationshipCandidatesAsync(
                int consumableId,
                ToolConsumableRelationshipType relationshipType,
                string? searchText,
                int maximumResults,
                CancellationToken cancellationToken = default)
        {
            LastCandidateMaximumResults = maximumResults;
            return Task.FromResult(ToolCandidates);
        }

        public Task<ToolConsumable?> UpdateToolConsumableAsync(
            int toolId,
            int consumableId,
            ToolConsumableRelationshipType originalRelationshipType,
            ToolConsumable toolConsumable,
            CancellationToken cancellationToken = default)
        {
            var relationship = Relationships.FirstOrDefault(candidate =>
                candidate.ToolId == toolId
                && candidate.ConsumableId == consumableId
                && candidate.RelationshipType == originalRelationshipType);
            if (relationship is null)
            {
                return Task.FromResult<ToolConsumable?>(null);
            }

            Relationships.Remove(relationship);
            Relationships.Add(toolConsumable);
            return Task.FromResult<ToolConsumable?>(toolConsumable);
        }

        public Task<int> CountRelatedConsumablesForToolAsync(
            int toolId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Relationships
                    .Where(relationship => relationship.ToolId == toolId)
                    .Select(relationship => relationship.ConsumableId)
                    .Distinct()
                    .Count());
        }

        public Task<int> CountRelatedToolsForConsumableAsync(
            int consumableId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Relationships
                    .Where(
                        relationship =>
                            relationship.ConsumableId == consumableId)
                    .Select(relationship => relationship.ToolId)
                    .Distinct()
                    .Count());
        }
    }
}
