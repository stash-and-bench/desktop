namespace ModelKitManager.Domain.Entities;

public sealed class ToolCategory : WorkshopLookupEntity
{
    public ICollection<Tool> Tools { get; } = new List<Tool>();
}
