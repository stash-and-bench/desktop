namespace ModelKitManager.Domain.Entities;

public sealed class Manufacturer : LookupEntity
{
    public ICollection<ModelKit> ModelKits { get; } = new List<ModelKit>();
}
