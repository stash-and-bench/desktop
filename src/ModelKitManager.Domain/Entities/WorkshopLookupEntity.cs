namespace ModelKitManager.Domain.Entities;

public abstract class WorkshopLookupEntity : LookupEntity
{
    public string? Description { get; set; }

    public int SortOrder { get; set; }
}
