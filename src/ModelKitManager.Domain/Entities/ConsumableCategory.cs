namespace ModelKitManager.Domain.Entities;

public sealed class ConsumableCategory : WorkshopLookupEntity
{
    public ICollection<Consumable> Consumables { get; } = new List<Consumable>();
}
