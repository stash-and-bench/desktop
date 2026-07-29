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
            error => error.Message.Contains("already exists", StringComparison.Ordinal));
    }

    [Fact]
    public void ExactQuantity_UsesMinimumThreshold()
    {
        var consumable = ValidConsumable();
        consumable.TrackingMode = ConsumableTrackingMode.ExactQuantity;
        consumable.CurrentQuantity = 2;
        consumable.MinimumQuantity = 2;

        Assert.Equal(
            ConsumableStockState.Low,
            ConsumableStockStateCalculator.Calculate(consumable));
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
            new CurrencyOptions
            {
                LocalCurrency = "UAH"
            },
            TimeProvider.System);
    }

    private static Consumable ValidConsumable()
    {
        return new Consumable
        {
            Name = "Primer",
            ConsumableCategoryId = 1
        };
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
                id == 1 ? new Consumable { Id = 1 } : null);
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
            return Task.FromResult(consumable);
        }

        public Task<bool> UpdateConsumableAsync(
            Consumable consumable,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(consumable.Id == 1);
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
            return Task.FromResult(ExistingRelationship);
        }

        public Task<ToolConsumable> AddToolConsumableAsync(
            ToolConsumable toolConsumable,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(toolConsumable);
        }

        public Task<bool> DeleteToolConsumableAsync(
            int toolId,
            int consumableId,
            ToolConsumableRelationshipType relationshipType,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(false);
        }
    }
}
