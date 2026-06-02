using Microsoft.EntityFrameworkCore;
using ModelKitManager.Domain.Entities;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class ModelKitManagerDatabaseInitializer(IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
{
    private static readonly string[] ScaleNames =
    [
        "1/144",
        "1/100",
        "1/72",
        "1/56",
        "1/48",
        "1/35",
        "1/32",
        "1/24",
        "1/20",
        "1/12",
        "28mm",
        "32mm"
    ];

    private static readonly string[] ManufacturerNames =
    [
        "Bandai",
        "Kotobukiya",
        "Tamiya",
        "Hasegawa",
        "Meng",
        "Takom",
        "Trumpeter",
        "MiniArt",
        "Zvezda",
        "Games Workshop",
        "Vallejo",
        "AMMO by Mig",
        "AK Interactive",
        "Other"
    ];

    private static readonly string[] KitKindNames =
    [
        "Sci-Fi",
        "Mecha",
        "Gundam / Gunpla",
        "Plane",
        "AFV",
        "Ship",
        "Car",
        "Motorcycle",
        "Figure",
        "Miniature",
        "Diorama",
        "Accessories",
        "Other"
    ];

    public void Initialize()
    {
        using var dbContext = dbContextFactory.CreateDbContext();

        dbContext.Database.Migrate();

        SeedLookups(dbContext);

        if (dbContext.ChangeTracker.HasChanges())
        {
            dbContext.SaveChanges();
        }
    }

    private static void SeedLookups(ModelKitManagerDbContext dbContext)
    {
        AddMissingLookups(dbContext.Scales, ScaleNames);
        AddMissingLookups(dbContext.Manufacturers, ManufacturerNames);
        AddMissingLookups(dbContext.KitKinds, KitKindNames);
    }

    private static void AddMissingLookups<TLookup>(DbSet<TLookup> lookups, IEnumerable<string> names)
        where TLookup : LookupEntity, new()
    {
        var existingNames = lookups
            .AsNoTracking()
            .Select(lookup => lookup.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var name in names)
        {
            if (existingNames.Add(name))
            {
                lookups.Add(new TLookup
                {
                    Name = name
                });
            }
        }
    }
}
