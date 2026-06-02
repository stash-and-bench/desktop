namespace ModelKitManager.Application.Results;

public sealed record ValidationError(string Field, string Message);
