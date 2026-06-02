using Microsoft.EntityFrameworkCore;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Entities;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class EfLookupStore<TLookup>(IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
    : ILookupStore<TLookup>
    where TLookup : LookupEntity, new()
{
    public async Task<IReadOnlyList<TLookup>> ListAsync(
        bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var query = dbContext.Set<TLookup>().AsNoTracking();

        if (activeOnly)
        {
            query = query.Where(lookup => lookup.IsActive);
        }

        return await query
            .OrderBy(lookup => lookup.Name)
            .ThenBy(lookup => lookup.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<TLookup?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.Set<TLookup>()
            .AsNoTracking()
            .SingleOrDefaultAsync(lookup => lookup.Id == id, cancellationToken);
    }

    public async Task<bool> NameExistsAsync(
        string name,
        int? excludingId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var normalizedName = name.Trim().ToUpperInvariant();

        return await dbContext.Set<TLookup>()
            .AsNoTracking()
            .AnyAsync(
                lookup => lookup.Name.ToUpper() == normalizedName
                    && (!excludingId.HasValue || lookup.Id != excludingId.Value),
                cancellationToken);
    }

    public async Task<TLookup> AddAsync(
        TLookup lookup,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentException.ThrowIfNullOrWhiteSpace(lookup.Name);

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = new TLookup
        {
            Name = lookup.Name.Trim(),
            IsActive = lookup.IsActive
        };

        dbContext.Set<TLookup>().Add(entity);

        await dbContext.SaveChangesAsync(cancellationToken);

        return entity;
    }

    public async Task<bool> UpdateAsync(
        TLookup lookup,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentException.ThrowIfNullOrWhiteSpace(lookup.Name);

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.Set<TLookup>()
            .SingleOrDefaultAsync(existingLookup => existingLookup.Id == lookup.Id, cancellationToken);

        if (entity is null)
        {
            return false;
        }

        entity.Name = lookup.Name.Trim();
        entity.IsActive = lookup.IsActive;

        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.Set<TLookup>()
            .SingleOrDefaultAsync(lookup => lookup.Id == id, cancellationToken);

        if (entity is null)
        {
            return false;
        }

        dbContext.Set<TLookup>().Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }
}
