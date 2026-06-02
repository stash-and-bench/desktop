namespace ModelKitManager.Domain.Entities;

public sealed class ModelKit
{
    private ModelKit()
    {
    }

    public ModelKit(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name;
        CreatedAtUtc = DateTimeOffset.UtcNow;
    }

    public int Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }
}
