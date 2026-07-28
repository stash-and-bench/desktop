namespace ModelKitManager.Domain.Entities;

public sealed class Seller : LookupEntity
{
    public ICollection<ModelKit> ModelKits { get; } = new List<ModelKit>();

    public ICollection<Tool> Tools { get; } = new List<Tool>();

    public ICollection<Consumable> Consumables { get; } = new List<Consumable>();
}
