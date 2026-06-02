namespace ModelKitManager.Domain.Entities;

public sealed class Scale : LookupEntity
{
    public ICollection<ModelKit> ModelKits { get; } = new List<ModelKit>();
}
