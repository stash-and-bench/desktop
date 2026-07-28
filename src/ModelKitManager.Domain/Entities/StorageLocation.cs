namespace ModelKitManager.Domain.Entities;

public sealed class StorageLocation : WorkshopLookupEntity
{
    public ICollection<Tool> Tools { get; } = new List<Tool>();

    public ICollection<Consumable> Consumables { get; } = new List<Consumable>();
}
