using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class ToolConsumableRelationshipViewModel
{
    private const string EmptyValue = "-";

    public ToolConsumableRelationshipViewModel(
        ToolConsumableRelationshipDto relationship)
    {
        Relationship = relationship;
        ToolId = relationship.ToolId;
        ToolName = relationship.ToolName;
        ToolCategory = relationship.ToolCategory;
        ToolManufacturer = ToDisplayValue(relationship.ToolManufacturer);
        ToolStatus = relationship.ToolStatus.ToDisplayName();
        ConsumableId = relationship.ConsumableId;
        ConsumableName = relationship.ConsumableName;
        ConsumableManufacturer =
            ToDisplayValue(relationship.ConsumableManufacturer);
        ConsumableProductCode =
            ToDisplayValue(relationship.ConsumableProductCode);
        CurrentStock = relationship.ConsumableTrackingMode switch
        {
            ConsumableTrackingMode.ExactQuantity =>
                ConsumableListItemViewModel.FormatQuantity(
                    relationship.CurrentQuantity,
                    relationship.QuantityUnit),
            ConsumableTrackingMode.ApproximateLevel =>
                relationship.ApproximateLevel?.ToDisplayName() ?? "Unknown",
            _ => "Not tracked"
        };
        StockState = relationship.StockState.ToDisplayName();
        StorageLocation = ToDisplayValue(relationship.StorageLocation);
        RelationshipType = relationship.RelationshipType.ToDisplayName();
        RelationshipTypeValue = relationship.RelationshipType;
        Notes = ToDisplayValue(relationship.Notes);
    }

    public ToolConsumableRelationshipDto Relationship { get; }

    public int ToolId { get; }

    public string ToolName { get; }

    public string ToolCategory { get; }

    public string ToolManufacturer { get; }

    public string ToolStatus { get; }

    public int ConsumableId { get; }

    public string ConsumableName { get; }

    public string ConsumableManufacturer { get; }

    public string ConsumableProductCode { get; }

    public string CurrentStock { get; }

    public string StockState { get; }

    public string StorageLocation { get; }

    public string RelationshipType { get; }

    public ToolConsumableRelationshipType RelationshipTypeValue { get; }

    public string Notes { get; }

    private static string ToDisplayValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyValue : value;
}

public sealed class ConsumableRelationshipCandidateViewModel
{
    public ConsumableRelationshipCandidateViewModel(
        ConsumableRelationshipCandidateDto candidate)
    {
        Candidate = candidate;
        Id = candidate.Id;
        Name = candidate.Name;
        Manufacturer = ToDisplayValue(candidate.Manufacturer);
        ProductCode = ToDisplayValue(candidate.ProductCode);
        CurrentStock = candidate.TrackingMode switch
        {
            ConsumableTrackingMode.ExactQuantity =>
                ConsumableListItemViewModel.FormatQuantity(
                    candidate.CurrentQuantity,
                    candidate.QuantityUnit),
            ConsumableTrackingMode.ApproximateLevel =>
                candidate.ApproximateLevel?.ToDisplayName() ?? "Unknown",
            _ => "Not tracked"
        };
        StockState = candidate.StockState.ToDisplayName();
        StorageLocation = ToDisplayValue(candidate.StorageLocation);
    }

    public ConsumableRelationshipCandidateDto Candidate { get; }

    public int Id { get; }

    public string Name { get; }

    public string Manufacturer { get; }

    public string ProductCode { get; }

    public string CurrentStock { get; }

    public string StockState { get; }

    public string StorageLocation { get; }

    private static string ToDisplayValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "-" : value;
}

public sealed class ToolRelationshipCandidateViewModel
{
    public ToolRelationshipCandidateViewModel(
        ToolRelationshipCandidateDto candidate)
    {
        Candidate = candidate;
        Id = candidate.Id;
        Name = candidate.Name;
        Category = candidate.Category;
        Manufacturer = string.IsNullOrWhiteSpace(candidate.Manufacturer)
            ? "-"
            : candidate.Manufacturer;
        ProductCode = string.IsNullOrWhiteSpace(candidate.ProductCode)
            ? "-"
            : candidate.ProductCode;
        Status = candidate.Status.ToDisplayName();
    }

    public ToolRelationshipCandidateDto Candidate { get; }

    public int Id { get; }

    public string Name { get; }

    public string Category { get; }

    public string Manufacturer { get; }

    public string ProductCode { get; }

    public string Status { get; }
}

public sealed class ToolConsumableRelationshipTypeOption
{
    public ToolConsumableRelationshipTypeOption(
        string displayName,
        ToolConsumableRelationshipType relationshipType)
    {
        DisplayName = displayName;
        RelationshipType = relationshipType;
    }

    public string DisplayName { get; }

    public ToolConsumableRelationshipType RelationshipType { get; }
}
