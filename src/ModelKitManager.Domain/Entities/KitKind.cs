namespace ModelKitManager.Domain.Entities;

public sealed class KitKind : LookupEntity
{
    public ICollection<ModelKit> ModelKits { get; } = new List<ModelKit>();
}
