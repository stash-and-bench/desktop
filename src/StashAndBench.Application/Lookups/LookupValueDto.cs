namespace StashAndBench.Application.Lookups;

public sealed record LookupValueDto(
    int Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
