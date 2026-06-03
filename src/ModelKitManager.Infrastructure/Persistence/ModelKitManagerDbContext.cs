using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class ModelKitManagerDbContext(DbContextOptions<ModelKitManagerDbContext> options)
    : DbContext(options)
{
    private static readonly ValueConverter<DateOnly?, string?> NullableDateOnlyToStringConverter = new(
        date => date.HasValue ? date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
        value => ParseStoredDateOnly(value));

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

    public DbSet<ModelKit> ModelKits => Set<ModelKit>();

    public DbSet<Manufacturer> Manufacturers => Set<Manufacturer>();

    public DbSet<Scale> Scales => Set<Scale>();

    public DbSet<Seller> Sellers => Set<Seller>();

    public DbSet<KitKind> KitKinds => Set<KitKind>();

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
        var timestamp = DateTimeOffset.UtcNow;

        foreach (var entry in ChangeTracker.Entries<LookupEntity>())
        {
            UpdateLookupTimestamps(entry, timestamp);
        }

        foreach (var entry in ChangeTracker.Entries<ModelKit>())
        {
            UpdateModelKitTimestamps(entry, timestamp);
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
}
