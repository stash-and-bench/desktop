using StashAndBench.Domain.Enums;

namespace StashAndBench.Application.Lookups;

public sealed record KitStatusLookupItemDto(KitStatus Status, string DisplayName);
