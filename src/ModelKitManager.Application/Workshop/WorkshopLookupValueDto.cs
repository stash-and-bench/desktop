namespace ModelKitManager.Application.Workshop;

public sealed record WorkshopLookupValueDto(
    int Id,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public string DisplayName => IsActive ? Name : $"{Name} (inactive)";
}
