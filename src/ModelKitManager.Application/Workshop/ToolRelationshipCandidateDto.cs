using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

public sealed record ToolRelationshipCandidateDto
{
    public ToolRelationshipCandidateDto(
        int id,
        string name,
        string category,
        string? manufacturer,
        string? productCode,
        ToolStatus status)
    {
        Id = id;
        Name = name;
        Category = category;
        Manufacturer = manufacturer;
        ProductCode = productCode;
        Status = status;
    }

    public int Id { get; init; }

    public string Name { get; init; }

    public string Category { get; init; }

    public string? Manufacturer { get; init; }

    public string? ProductCode { get; init; }

    public ToolStatus Status { get; init; }
}
