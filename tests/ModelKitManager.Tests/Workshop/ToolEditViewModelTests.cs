using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Tests.Workshop;

public sealed class ToolEditViewModelTests
{
    [Fact]
    public async Task Save_InvalidFieldsShowsFieldErrorsAndDoesNotCallService()
    {
        var workshop = new StubWorkshopService();
        var viewModel = new ToolEditViewModel(
            workshop,
            new StubKitLookupService(),
            new StubWorkshopLookupService(),
            new StubDialogService(),
            new StubCurrencyConversionService(),
            new CurrencyOptions(),
            new StubLocalCurrencySettingsService())
        {
            Name = " ",
            QuantityText = "0",
            ProductUrl = "file:///invalid"
        };

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasNameValidationMessage);
        Assert.True(viewModel.HasCategoryValidationMessage);
        Assert.True(viewModel.HasQuantityValidationMessage);
        Assert.True(viewModel.HasProductUrlValidationMessage);
        Assert.Equal(0, workshop.CreateCalls);
    }

    private sealed class StubWorkshopService : IWorkshopService
    {
        public int CreateCalls { get; private set; }

        public Task<IReadOnlyList<ToolListItemDto>> ListToolItemsAsync(
            ToolListQuery? query = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ToolListItemDto>>([]);

        public Task<ToolDetailsDto?> GetToolDetailsAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ToolDetailsDto?>(null);

        public Task<IReadOnlyList<Tool>> ListToolsAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Tool>>([]);

        public Task<Tool?> GetToolAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<Tool?>(null);

        public Task<WorkshopSaveResult<Tool>> CreateToolAsync(
            Tool tool,
            CancellationToken cancellationToken = default)
        {
            CreateCalls++;
            return Task.FromResult(WorkshopSaveResult<Tool>.Success(tool));
        }

        public Task<WorkshopSaveResult<Tool>> UpdateToolAsync(
            int id,
            Tool tool,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(WorkshopSaveResult<Tool>.Success(tool));

        public Task<bool> DeleteToolAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<IReadOnlyList<ToolMaintenanceRecord>> ListMaintenanceRecordsAsync(
            int toolId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ToolMaintenanceRecord>>([]);

        public Task<IReadOnlyList<ToolMaintenanceRecordDto>> ListMaintenanceHistoryAsync(
            int toolId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ToolMaintenanceRecordDto>>([]);

        public Task<ToolMaintenanceRecordDto?> GetMaintenanceRecordDetailsAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ToolMaintenanceRecordDto?>(null);

        public Task<IReadOnlyList<MaintenanceDueItemDto>> ListMaintenanceDueAsync(
            MaintenanceDueQuery? query = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MaintenanceDueItemDto>>([]);

        public Task<WorkshopSaveResult<ToolMaintenanceRecord>> CreateMaintenanceRecordAsync(
            ToolMaintenanceRecord maintenanceRecord,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                WorkshopSaveResult<ToolMaintenanceRecord>.Success(maintenanceRecord));

        public Task<WorkshopSaveResult<ToolMaintenanceRecord>> UpdateMaintenanceRecordAsync(
            int id,
            ToolMaintenanceRecord maintenanceRecord,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                WorkshopSaveResult<ToolMaintenanceRecord>.Success(maintenanceRecord));

        public Task<bool> DeleteMaintenanceRecordAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<IReadOnlyList<ConsumableListItemDto>> ListConsumableItemsAsync(
            ConsumableListQuery? query = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ConsumableListItemDto>>([]);

        public Task<ConsumableDetailsDto?> GetConsumableDetailsAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ConsumableDetailsDto?>(null);

        public Task<IReadOnlyList<Consumable>> ListConsumablesAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Consumable>>([]);

        public Task<Consumable?> GetConsumableAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<Consumable?>(null);

        public Task<WorkshopSaveResult<Consumable>> CreateConsumableAsync(
            Consumable consumable,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(WorkshopSaveResult<Consumable>.Success(consumable));

        public Task<WorkshopSaveResult<Consumable>> UpdateConsumableAsync(
            int id,
            Consumable consumable,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(WorkshopSaveResult<Consumable>.Success(consumable));

        public Task<bool> DeleteConsumableAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<WorkshopSaveResult<Consumable>> AdjustConsumableQuantityAsync(
            int id,
            decimal adjustment,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(WorkshopSaveResult<Consumable>.Missing());

        public Task<WorkshopSaveResult<Consumable>> SetConsumableQuantityAsync(
            int id,
            decimal quantity,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(WorkshopSaveResult<Consumable>.Missing());

        public Task<WorkshopSaveResult<Consumable>>
            SetConsumableApproximateLevelAsync(
                int id,
                ConsumableApproximateLevel level,
                CancellationToken cancellationToken = default) =>
            Task.FromResult(WorkshopSaveResult<Consumable>.Missing());

        public Task<IReadOnlyList<ToolConsumable>> ListToolConsumablesAsync(
            int toolId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ToolConsumable>>([]);

        public Task<WorkshopSaveResult<ToolConsumable>> AddToolConsumableAsync(
            ToolConsumable toolConsumable,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(WorkshopSaveResult<ToolConsumable>.Success(toolConsumable));

        public Task<bool> DeleteToolConsumableAsync(
            int toolId,
            int consumableId,
            ToolConsumableRelationshipType relationshipType,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<IReadOnlyList<ToolConsumableRelationshipDto>>
            ListToolConsumableRelationshipsForToolAsync(
                int toolId,
                CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ToolConsumableRelationshipDto>>([]);

        public Task<IReadOnlyList<ToolConsumableRelationshipDto>>
            ListToolConsumableRelationshipsForConsumableAsync(
                int consumableId,
                CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ToolConsumableRelationshipDto>>([]);

        public Task<IReadOnlyList<ConsumableRelationshipCandidateDto>>
            SearchConsumableRelationshipCandidatesAsync(
                int toolId,
                ToolConsumableRelationshipType relationshipType,
                string? searchText,
                CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ConsumableRelationshipCandidateDto>>(
                []);

        public Task<IReadOnlyList<ToolRelationshipCandidateDto>>
            SearchToolRelationshipCandidatesAsync(
                int consumableId,
                ToolConsumableRelationshipType relationshipType,
                string? searchText,
                CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ToolRelationshipCandidateDto>>([]);

        public Task<WorkshopSaveResult<ToolConsumable>>
            UpdateToolConsumableAsync(
                int toolId,
                int consumableId,
                ToolConsumableRelationshipType originalRelationshipType,
                ToolConsumable toolConsumable,
                CancellationToken cancellationToken = default) =>
            Task.FromResult(
                WorkshopSaveResult<ToolConsumable>.Success(toolConsumable));

        public Task<int> CountRelatedConsumablesForToolAsync(
            int toolId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<int> CountRelatedToolsForConsumableAsync(
            int consumableId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }

    private sealed class StubKitLookupService : IKitLookupService
    {
        public Task<IReadOnlyList<LookupItemDto>> ListManufacturersAsync(
            bool activeOnly = true,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LookupItemDto>>([]);

        public Task<IReadOnlyList<LookupItemDto>> ListScalesAsync(
            bool activeOnly = true,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LookupItemDto>>([]);

        public Task<IReadOnlyList<LookupItemDto>> ListSellersAsync(
            bool activeOnly = true,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LookupItemDto>>([]);

        public Task<IReadOnlyList<LookupItemDto>> ListKitKindsAsync(
            bool activeOnly = true,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LookupItemDto>>([]);

        public IReadOnlyList<KitStatusLookupItemDto> ListKitStatuses() => [];
    }

    private sealed class StubWorkshopLookupService : IWorkshopLookupService
    {
        public Task<IReadOnlyList<WorkshopLookupValueDto>> ListAsync(
            WorkshopLookupType lookupType,
            bool activeOnly = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<WorkshopLookupValueDto>>([]);

        public Task<WorkshopSaveResult<WorkshopLookupValueDto>> CreateAsync(
            WorkshopLookupType lookupType,
            WorkshopLookupSaveDto value,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(WorkshopSaveResult<WorkshopLookupValueDto>.Missing());

        public Task<WorkshopSaveResult<WorkshopLookupValueDto>> UpdateAsync(
            WorkshopLookupType lookupType,
            int id,
            WorkshopLookupSaveDto value,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(WorkshopSaveResult<WorkshopLookupValueDto>.Missing());

        public Task<DeleteWorkshopLookupResult> DeleteAsync(
            WorkshopLookupType lookupType,
            int id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(DeleteWorkshopLookupResult.Missing);
    }
}
