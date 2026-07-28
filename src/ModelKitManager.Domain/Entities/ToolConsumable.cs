using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Domain.Entities;

public sealed class ToolConsumable
{
    public int ToolId { get; set; }

    public Tool? Tool { get; set; }

    public int ConsumableId { get; set; }

    public Consumable? Consumable { get; set; }

    public ToolConsumableRelationshipType RelationshipType { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
