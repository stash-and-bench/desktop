namespace StashAndBench.Application.Results;

public sealed record ValidationError(string Field, string Message);
