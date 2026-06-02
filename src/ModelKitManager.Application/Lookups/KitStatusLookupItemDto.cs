using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Lookups;

public sealed record KitStatusLookupItemDto(KitStatus Status, string DisplayName);
