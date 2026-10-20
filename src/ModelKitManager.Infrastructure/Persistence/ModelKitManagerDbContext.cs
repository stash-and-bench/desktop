using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class ModelKitManagerDbContext : DbContext
{
    private readonly TimeProvider _timeProvider;
    internal IDisposable? OperationLease { get; init; }

    public override void Dispose()
    {
        try { base.Dispose(); }
        finally { OperationLease?.Dispose(); }
    }

    public override async ValueTask DisposeAsync()
    {
        try { await base.DisposeAsync(); }
        finally { OperationLease?.Dispose(); }
    }

    private static readonly ValueConverter<DateOnly?, string?> NullableDateOnlyToStringConverter = new(
        date => date.HasValue ? date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
        value => ParseStoredDateOnly(value));

    private static readonly ValueConverter<DateOnly, string> DateOnlyToStringConverter = new(
        date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        value => ParseStoredDateOnly(value) ?? DateOnly.MinValue);

    private static readonly ValueConverter<DateTimeOffset, string> DateTimeOffsetToStringConverter = new(
        value => FormatStoredDateTimeOffset(value),
        value => ParseStoredDateTimeOffset(value) ?? DateTimeOffset.MinValue);

    private static readonly ValueConverter<DateTimeOffset?, string?> NullableDateTimeOffsetToStringConverter = new(
        value => value.HasValue ? FormatStoredDateTimeOffset(value.Value) : null,
        value => ParseStoredDateTimeOffset(value));

    private static readonly ValueConverter<decimal?, string?> NullableDecimalToStringConverter = new(
        amount => amount.HasValue ? amount.Value.ToString("0.#############################", CultureInfo.InvariantCulture) : null,
        value => string.IsNullOrWhiteSpace(value) ? null : decimal.Parse(value, CultureInfo.InvariantCulture));

    private static readonly ValueConverter<CurrencyCode?, string?> NullableCurrencyCodeToStringConverter = new(
        currencyCode => currencyCode.HasValue ? currencyCode.Value.Value : null,
        value => string.IsNullOrWhiteSpace(value) ? null : CurrencyCode.Parse(value));

    public ModelKitManagerDbContext(
        DbContextOptions<ModelKitManagerDbContext> options,
        TimeProvider timeProvider)
        : base(options)
    {
        _timeProvider = timeProvider;
    }

    public DbSet<ModelKit> ModelKits => Set<ModelKit>();

    public DbSet<Manufacturer> Manufacturers => Set<Manufacturer>();

    public DbSet<Scale> Scales => Set<Scale>();

    public DbSet<Seller> Sellers => Set<Seller>();

    public DbSet<KitKind> KitKinds => Set<KitKind>();

    public DbSet<ToolCategory> ToolCategories => Set<ToolCategory>();

    public DbSet<Tool> Tools => Set<Tool>();

    public DbSet<ToolMaintenanceRecord> ToolMaintenanceRecords =>
        Set<ToolMaintenanceRecord>();

    public DbSet<ConsumableCategory> ConsumableCategories => Set<ConsumableCategory>();

    public DbSet<Consumable> Consumables => Set<Consumable>();

    public DbSet<ConsumablePhoto> ConsumablePhotos => Set<ConsumablePhoto>();

    public DbSet<ToolConsumable> ToolConsumables => Set<ToolConsumable>();

    public DbSet<StorageLocation> StorageLocations => Set<StorageLocation>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        UpdateTimestamps();

        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        UpdateTimestamps();

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureLookup<Manufacturer>(modelBuilder, "Manufacturers");
        ConfigureLookup<Scale>(modelBuilder, "Scales");
        ConfigureLookup<Seller>(modelBuilder, "Sellers");
        ConfigureLookup<KitKind>(modelBuilder, "KitKinds");
        ConfigureWorkshopLookup<ToolCategory>(modelBuilder, "ToolCategories");
        ConfigureWorkshopLookup<ConsumableCategory>(modelBuilder, "ConsumableCategories");
        ConfigureWorkshopLookup<StorageLocation>(modelBuilder, "StorageLocations");

        modelBuilder.Entity<ModelKit>(entity =>
        {
            entity.ToTable("ModelKits");
            entity.HasKey(modelKit => modelKit.Id);

            entity.Property(modelKit => modelKit.Name)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(modelKit => modelKit.ManufacturerCode)
                .HasMaxLength(100);

            entity.Property(modelKit => modelKit.Status)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entity.Property(modelKit => modelKit.BoughtDate)
                .HasConversion(NullableDateOnlyToStringConverter)
                .HasColumnType("TEXT")
                .HasMaxLength(10);

            ConfigureCurrencyAmount(entity.Property(modelKit => modelKit.OriginalCostAmount));
            ConfigureCurrencyAmount(entity.Property(modelKit => modelKit.CostUsd));
            ConfigureCurrencyAmount(entity.Property(modelKit => modelKit.CostEur));
            ConfigureCurrencyAmount(entity.Property(modelKit => modelKit.CostLocal));

            entity.Property(modelKit => modelKit.OriginalCostCurrency)
                .HasConversion(NullableCurrencyCodeToStringConverter)
                .HasColumnType("TEXT")
                .HasMaxLength(3);

            entity.Property(modelKit => modelKit.LocalCurrencyCode)
                .HasColumnType("TEXT")
                .HasMaxLength(3);

            entity.Property(modelKit => modelKit.ExchangeRateUpdatedAt)
                .HasConversion(NullableDateTimeOffsetToStringConverter)
                .HasColumnType("TEXT");

            entity.Property(modelKit => modelKit.ExternalUrl)
                .HasMaxLength(2048);

            entity.Property(modelKit => modelKit.Notes)
                .HasMaxLength(4000);

            entity.Property(modelKit => modelKit.CreatedAt)
                .HasConversion(DateTimeOffsetToStringConverter)
                .HasColumnType("TEXT")
                .IsRequired();

            entity.Property(modelKit => modelKit.UpdatedAt)
                .HasConversion(DateTimeOffsetToStringConverter)
                .HasColumnType("TEXT")
                .IsRequired();

            entity.HasOne(modelKit => modelKit.Manufacturer)
                .WithMany(manufacturer => manufacturer.ModelKits)
                .HasForeignKey(modelKit => modelKit.ManufacturerId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(modelKit => modelKit.Scale)
                .WithMany(scale => scale.ModelKits)
                .HasForeignKey(modelKit => modelKit.ScaleId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(modelKit => modelKit.KitKind)
                .WithMany(kitKind => kitKind.ModelKits)
                .HasForeignKey(modelKit => modelKit.KitKindId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(modelKit => modelKit.Seller)
                .WithMany(seller => seller.ModelKits)
                .HasForeignKey(modelKit => modelKit.SellerId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        ConfigureTool(modelBuilder);
        ConfigureToolMaintenanceRecord(modelBuilder);
        ConfigureConsumable(modelBuilder);
        ConfigureConsumablePhoto(modelBuilder);
        ConfigureToolConsumable(modelBuilder);
    }

    private static void ConfigureTool(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Tool>(entity =>
        {
            entity.ToTable("Tools");
            entity.HasKey(tool => tool.Id);

            entity.Property(tool => tool.Name)
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(tool => tool.ProductCode).HasMaxLength(100);
            entity.Property(tool => tool.Description).HasMaxLength(2000);
            entity.Property(tool => tool.Status)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();
            entity.Property(tool => tool.Condition)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();
            entity.Property(tool => tool.PurchaseDate)
                .HasConversion(NullableDateOnlyToStringConverter)
                .HasColumnType("TEXT")
                .HasMaxLength(10);

            ConfigureCost(
                entity.Property(tool => tool.OriginalCostAmount),
                entity.Property(tool => tool.OriginalCostCurrency),
                entity.Property(tool => tool.CostUsd),
                entity.Property(tool => tool.CostEur),
                entity.Property(tool => tool.CostLocal),
                entity.Property(tool => tool.LocalCurrencyCode),
                entity.Property(tool => tool.ExchangeRateUpdatedAt));

            entity.Property(tool => tool.ProductUrl).HasMaxLength(2048);
            entity.Property(tool => tool.SerialNumber).HasMaxLength(200);
            entity.Property(tool => tool.WarrantyExpirationDate)
                .HasConversion(NullableDateOnlyToStringConverter)
                .HasColumnType("TEXT")
                .HasMaxLength(10);
            entity.Property(tool => tool.Notes).HasMaxLength(4000);
            ConfigureTimestamps(
                entity.Property(tool => tool.CreatedAt),
                entity.Property(tool => tool.UpdatedAt));

            entity.HasIndex(tool => tool.Name);
            entity.HasIndex(tool => tool.ToolCategoryId);
            entity.HasIndex(tool => tool.ManufacturerId);
            entity.HasIndex(tool => tool.Status);
            entity.HasIndex(tool => tool.Condition);
            entity.HasIndex(tool => tool.StorageLocationId);
            entity.HasIndex(tool => tool.SellerId);

            entity.HasOne(tool => tool.ToolCategory)
                .WithMany(category => category.Tools)
                .HasForeignKey(tool => tool.ToolCategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(tool => tool.Manufacturer)
                .WithMany(manufacturer => manufacturer.Tools)
                .HasForeignKey(tool => tool.ManufacturerId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(tool => tool.Seller)
                .WithMany(seller => seller.Tools)
                .HasForeignKey(tool => tool.SellerId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(tool => tool.StorageLocation)
                .WithMany(location => location.Tools)
                .HasForeignKey(tool => tool.StorageLocationId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureToolMaintenanceRecord(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ToolMaintenanceRecord>(entity =>
        {
            entity.ToTable("ToolMaintenanceRecords");
            entity.HasKey(record => record.Id);

            entity.Property(record => record.MaintenanceDate)
                .HasConversion(DateOnlyToStringConverter)
                .HasColumnType("TEXT")
                .HasMaxLength(10)
                .IsRequired();
            entity.Property(record => record.MaintenanceType)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();
            entity.Property(record => record.Description)
                .HasMaxLength(2000)
                .IsRequired();
            entity.Property(record => record.PartsReplaced).HasMaxLength(2000);

            ConfigureCost(
                entity.Property(record => record.OriginalCostAmount),
                entity.Property(record => record.OriginalCostCurrency),
                entity.Property(record => record.CostUsd),
                entity.Property(record => record.CostEur),
                entity.Property(record => record.CostLocal),
                entity.Property(record => record.LocalCurrencyCode),
                entity.Property(record => record.ExchangeRateUpdatedAt));

            entity.Property(record => record.PerformedBy).HasMaxLength(200);
            entity.Property(record => record.NextMaintenanceDate)
                .HasConversion(NullableDateOnlyToStringConverter)
                .HasColumnType("TEXT")
                .HasMaxLength(10);
            entity.Property(record => record.Notes).HasMaxLength(4000);
            ConfigureTimestamps(
                entity.Property(record => record.CreatedAt),
                entity.Property(record => record.UpdatedAt));

            entity.HasIndex(record => new { record.ToolId, record.MaintenanceDate });
            entity.HasIndex(record => record.NextMaintenanceDate);

            entity.HasOne(record => record.Tool)
                .WithMany(tool => tool.MaintenanceRecords)
                .HasForeignKey(record => record.ToolId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureConsumable(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Consumable>(entity =>
        {
            entity.ToTable("Consumables");
            entity.HasKey(consumable => consumable.Id);

            entity.Property(consumable => consumable.Name)
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(consumable => consumable.ProductCode).HasMaxLength(100);
            entity.Property(consumable => consumable.Description).HasMaxLength(2000);
            entity.Property(consumable => consumable.TrackingMode)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();
            ConfigureCurrencyAmount(entity.Property(consumable => consumable.CurrentQuantity));
            entity.Property(consumable => consumable.QuantityUnit)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(consumable => consumable.ApproximateLevel)
                .HasConversion<string>()
                .HasMaxLength(32);
            ConfigureCurrencyAmount(entity.Property(consumable => consumable.MinimumQuantity));
            ConfigureCurrencyAmount(entity.Property(consumable => consumable.TargetQuantity));
            ConfigureCurrencyAmount(entity.Property(consumable => consumable.PackageSize));

            ConfigureCost(
                entity.Property(consumable => consumable.OriginalCostAmount),
                entity.Property(consumable => consumable.OriginalCostCurrency),
                entity.Property(consumable => consumable.CostUsd),
                entity.Property(consumable => consumable.CostEur),
                entity.Property(consumable => consumable.CostLocal),
                entity.Property(consumable => consumable.LocalCurrencyCode),
                entity.Property(consumable => consumable.ExchangeRateUpdatedAt));

            entity.Property(consumable => consumable.ProductUrl).HasMaxLength(2048);
            entity.Property(consumable => consumable.PurchaseDate)
                .HasConversion(NullableDateOnlyToStringConverter)
                .HasColumnType("TEXT")
                .HasMaxLength(10);
            entity.Property(consumable => consumable.OpenedDate)
                .HasConversion(NullableDateOnlyToStringConverter)
                .HasColumnType("TEXT")
                .HasMaxLength(10);
            entity.Property(consumable => consumable.ExpirationDate)
                .HasConversion(NullableDateOnlyToStringConverter)
                .HasColumnType("TEXT")
                .HasMaxLength(10);
            entity.Property(consumable => consumable.Notes).HasMaxLength(4000);
            ConfigureTimestamps(
                entity.Property(consumable => consumable.CreatedAt),
                entity.Property(consumable => consumable.UpdatedAt));

            entity.HasIndex(consumable => consumable.Name);
            entity.HasIndex(consumable => consumable.ConsumableCategoryId);
            entity.HasIndex(consumable => consumable.ManufacturerId);
            entity.HasIndex(consumable => consumable.ExpirationDate);
            entity.HasIndex(consumable => consumable.StorageLocationId);
            entity.HasIndex(consumable => consumable.SellerId);

            entity.HasOne(consumable => consumable.ConsumableCategory)
                .WithMany(category => category.Consumables)
                .HasForeignKey(consumable => consumable.ConsumableCategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(consumable => consumable.Manufacturer)
                .WithMany(manufacturer => manufacturer.Consumables)
                .HasForeignKey(consumable => consumable.ManufacturerId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(consumable => consumable.Seller)
                .WithMany(seller => seller.Consumables)
                .HasForeignKey(consumable => consumable.SellerId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(consumable => consumable.StorageLocation)
                .WithMany(location => location.Consumables)
                .HasForeignKey(consumable => consumable.StorageLocationId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureToolConsumable(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ToolConsumable>(entity =>
        {
            entity.ToTable("ToolConsumables");
            entity.HasKey(relationship => new
            {
                relationship.ToolId,
                relationship.ConsumableId,
                relationship.RelationshipType
            });

            entity.Property(relationship => relationship.RelationshipType)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(relationship => relationship.Notes).HasMaxLength(4000);
            entity.Property(relationship => relationship.CreatedAt)
                .HasConversion(DateTimeOffsetToStringConverter)
                .HasColumnType("TEXT")
                .IsRequired();

            entity.HasIndex(relationship => relationship.ConsumableId);
            entity.HasIndex(relationship => new
            {
                relationship.ToolId,
                relationship.ConsumableId,
                relationship.RelationshipType
            }).IsUnique();

            entity.HasOne(relationship => relationship.Tool)
                .WithMany(tool => tool.ToolConsumables)
                .HasForeignKey(relationship => relationship.ToolId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(relationship => relationship.Consumable)
                .WithMany(consumable => consumable.ToolConsumables)
                .HasForeignKey(relationship => relationship.ConsumableId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureConsumablePhoto(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ConsumablePhoto>(entity =>
        {
            entity.ToTable("ConsumablePhotos");
            entity.HasKey(photo => photo.ConsumableId);

            entity.Property(photo => photo.Content)
                .HasColumnType("BLOB")
                .IsRequired();
            entity.Property(photo => photo.ThumbnailContent)
                .HasColumnType("BLOB")
                .IsRequired();
            entity.Property(photo => photo.ContentType)
                .HasMaxLength(32)
                .IsRequired();
            entity.Property(photo => photo.Width).IsRequired();
            entity.Property(photo => photo.Height).IsRequired();
            entity.Property(photo => photo.ContentLength).IsRequired();
            entity.Property(photo => photo.ThumbnailWidth).IsRequired();
            entity.Property(photo => photo.ThumbnailHeight).IsRequired();
            entity.Property(photo => photo.ThumbnailContentLength).IsRequired();
            ConfigureTimestamps(
                entity.Property(photo => photo.CreatedAt),
                entity.Property(photo => photo.UpdatedAt));

            entity.HasOne(photo => photo.Consumable)
                .WithOne(consumable => consumable.Photo)
                .HasForeignKey<ConsumablePhoto>(photo => photo.ConsumableId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureLookup<TLookup>(ModelBuilder modelBuilder, string tableName)
        where TLookup : LookupEntity
    {
        modelBuilder.Entity<TLookup>(entity =>
        {
            entity.ToTable(tableName);
            entity.HasKey(lookup => lookup.Id);

            entity.Property(lookup => lookup.Name)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(lookup => lookup.IsActive)
                .IsRequired();

            entity.Property(lookup => lookup.CreatedAt)
                .HasConversion(DateTimeOffsetToStringConverter)
                .HasColumnType("TEXT")
                .IsRequired();

            entity.Property(lookup => lookup.UpdatedAt)
                .HasConversion(DateTimeOffsetToStringConverter)
                .HasColumnType("TEXT")
                .IsRequired();

            entity.HasIndex(lookup => lookup.Name)
                .IsUnique();
        });
    }

    private static void ConfigureWorkshopLookup<TLookup>(
        ModelBuilder modelBuilder,
        string tableName)
        where TLookup : WorkshopLookupEntity
    {
        ConfigureLookup<TLookup>(modelBuilder, tableName);

        modelBuilder.Entity<TLookup>(entity =>
        {
            entity.Property(lookup => lookup.Name)
                .UseCollation("NOCASE");
            entity.Property(lookup => lookup.Description)
                .HasMaxLength(1000);
            entity.Property(lookup => lookup.SortOrder)
                .IsRequired();
        });
    }

    private static void ConfigureCost(
        PropertyBuilder<decimal?> originalCostAmount,
        PropertyBuilder<CurrencyCode?> originalCostCurrency,
        PropertyBuilder<decimal?> costUsd,
        PropertyBuilder<decimal?> costEur,
        PropertyBuilder<decimal?> costLocal,
        PropertyBuilder<string?> localCurrencyCode,
        PropertyBuilder<DateTimeOffset?> exchangeRateUpdatedAt)
    {
        ConfigureCurrencyAmount(originalCostAmount);
        ConfigureCurrencyAmount(costUsd);
        ConfigureCurrencyAmount(costEur);
        ConfigureCurrencyAmount(costLocal);

        originalCostCurrency
            .HasConversion(NullableCurrencyCodeToStringConverter)
            .HasColumnType("TEXT")
            .HasMaxLength(3);

        localCurrencyCode
            .HasColumnType("TEXT")
            .HasMaxLength(3);

        exchangeRateUpdatedAt
            .HasConversion(NullableDateTimeOffsetToStringConverter)
            .HasColumnType("TEXT");
    }

    private static void ConfigureTimestamps(
        PropertyBuilder<DateTimeOffset> createdAt,
        PropertyBuilder<DateTimeOffset> updatedAt)
    {
        createdAt
            .HasConversion(DateTimeOffsetToStringConverter)
            .HasColumnType("TEXT")
            .IsRequired();
        updatedAt
            .HasConversion(DateTimeOffsetToStringConverter)
            .HasColumnType("TEXT")
            .IsRequired();
    }

    private static void ConfigureCurrencyAmount(PropertyBuilder<decimal?> propertyBuilder)
    {
        propertyBuilder
            .HasConversion(NullableDecimalToStringConverter)
            .HasColumnType("TEXT")
            .HasMaxLength(32);
    }

    internal static DateOnly? ParseStoredDateOnly(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return DateOnly.TryParseExact(
                value.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed)
            && parsed != DateOnly.MinValue
                ? parsed
                : null;
    }

    internal static string FormatStoredDateTimeOffset(DateTimeOffset value)
    {
        return value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
    }

    internal static DateTimeOffset? ParseStoredDateTimeOffset(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();

        if (DateTimeOffset.TryParse(
            trimmed,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces,
            out var parsed))
        {
            return parsed;
        }

        return long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var legacyValue)
            ? ParseLegacyDateTimeOffset(legacyValue)
            : null;
    }

    private static DateTimeOffset? ParseLegacyDateTimeOffset(long value)
    {
        try
        {
            var ticks = (value >> 11) * 1000;
            var offsetMinutes = (int)((value << 53) >> 53);

            if (ticks < DateTimeOffset.MinValue.Ticks
                || ticks > DateTimeOffset.MaxValue.Ticks)
            {
                return null;
            }

            return new DateTimeOffset(ticks, TimeSpan.FromMinutes(offsetMinutes));
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    private void UpdateTimestamps()
    {
        var timestamp = _timeProvider.GetUtcNow();

        foreach (var entry in ChangeTracker.Entries<LookupEntity>())
        {
            UpdateLookupTimestamps(entry, timestamp);
        }

        foreach (var entry in ChangeTracker.Entries<ModelKit>())
        {
            UpdateModelKitTimestamps(entry, timestamp);
        }

        foreach (var entry in ChangeTracker.Entries<Tool>())
        {
            UpdateToolTimestamps(entry, timestamp);
        }

        foreach (var entry in ChangeTracker.Entries<ToolMaintenanceRecord>())
        {
            UpdateMaintenanceRecordTimestamps(entry, timestamp);
        }

        foreach (var entry in ChangeTracker.Entries<Consumable>())
        {
            UpdateConsumableTimestamps(entry, timestamp);
        }

        foreach (var entry in ChangeTracker.Entries<ConsumablePhoto>())
        {
            UpdateConsumablePhotoTimestamps(entry, timestamp);
        }

        foreach (var entry in ChangeTracker.Entries<ToolConsumable>())
        {
            if (entry.State == EntityState.Added && entry.Entity.CreatedAt == default)
            {
                entry.Entity.CreatedAt = timestamp;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Property(relationship => relationship.CreatedAt).IsModified = false;
            }
        }
    }

    private static void UpdateLookupTimestamps(EntityEntry<LookupEntity> entry, DateTimeOffset timestamp)
    {
        if (entry.State == EntityState.Added)
        {
            if (entry.Entity.CreatedAt == default)
            {
                entry.Entity.CreatedAt = timestamp;
            }

            if (entry.Entity.UpdatedAt == default)
            {
                entry.Entity.UpdatedAt = timestamp;
            }
        }
        else if (entry.State == EntityState.Modified)
        {
            entry.Property(lookup => lookup.CreatedAt).IsModified = false;
            entry.Entity.UpdatedAt = timestamp;
        }
    }

    private static void UpdateModelKitTimestamps(EntityEntry<ModelKit> entry, DateTimeOffset timestamp)
    {
        if (entry.State == EntityState.Added)
        {
            if (entry.Entity.CreatedAt == default)
            {
                entry.Entity.CreatedAt = timestamp;
            }

            if (entry.Entity.UpdatedAt == default)
            {
                entry.Entity.UpdatedAt = timestamp;
            }
        }
        else if (entry.State == EntityState.Modified)
        {
            entry.Property(modelKit => modelKit.CreatedAt).IsModified = false;
            entry.Entity.UpdatedAt = timestamp;
        }
    }

    private static void UpdateToolTimestamps(EntityEntry<Tool> entry, DateTimeOffset timestamp)
    {
        if (entry.State == EntityState.Added)
        {
            if (entry.Entity.CreatedAt == default)
            {
                entry.Entity.CreatedAt = timestamp;
            }

            if (entry.Entity.UpdatedAt == default)
            {
                entry.Entity.UpdatedAt = timestamp;
            }
        }
        else if (entry.State == EntityState.Modified)
        {
            entry.Property(tool => tool.CreatedAt).IsModified = false;
            entry.Entity.UpdatedAt = timestamp;
        }
    }

    private static void UpdateMaintenanceRecordTimestamps(
        EntityEntry<ToolMaintenanceRecord> entry,
        DateTimeOffset timestamp)
    {
        if (entry.State == EntityState.Added)
        {
            if (entry.Entity.CreatedAt == default)
            {
                entry.Entity.CreatedAt = timestamp;
            }

            if (entry.Entity.UpdatedAt == default)
            {
                entry.Entity.UpdatedAt = timestamp;
            }
        }
        else if (entry.State == EntityState.Modified)
        {
            entry.Property(record => record.CreatedAt).IsModified = false;
            entry.Entity.UpdatedAt = timestamp;
        }
    }

    private static void UpdateConsumableTimestamps(
        EntityEntry<Consumable> entry,
        DateTimeOffset timestamp)
    {
        if (entry.State == EntityState.Added)
        {
            if (entry.Entity.CreatedAt == default)
            {
                entry.Entity.CreatedAt = timestamp;
            }

            if (entry.Entity.UpdatedAt == default)
            {
                entry.Entity.UpdatedAt = timestamp;
            }
        }
        else if (entry.State == EntityState.Modified)
        {
            entry.Property(consumable => consumable.CreatedAt).IsModified = false;
            entry.Entity.UpdatedAt = timestamp;
        }
    }

    private static void UpdateConsumablePhotoTimestamps(
        EntityEntry<ConsumablePhoto> entry,
        DateTimeOffset timestamp)
    {
        if (entry.State == EntityState.Added)
        {
            if (entry.Entity.CreatedAt == default)
            {
                entry.Entity.CreatedAt = timestamp;
            }

            if (entry.Entity.UpdatedAt == default)
            {
                entry.Entity.UpdatedAt = timestamp;
            }
        }
        else if (entry.State == EntityState.Modified)
        {
            entry.Property(photo => photo.CreatedAt).IsModified = false;
            entry.Entity.UpdatedAt = timestamp;
        }
    }
}
