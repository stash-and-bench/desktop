using Microsoft.EntityFrameworkCore;
using ModelKitManager.Domain.Entities;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class ModelKitManagerDbContext(DbContextOptions<ModelKitManagerDbContext> options)
    : DbContext(options)
{
    public DbSet<ModelKit> ModelKits => Set<ModelKit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ModelKit>(entity =>
        {
            entity.ToTable("ModelKits");
            entity.HasKey(modelKit => modelKit.Id);
            entity.Property(modelKit => modelKit.Name)
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(modelKit => modelKit.CreatedAtUtc)
                .IsRequired();
        });
    }
}
