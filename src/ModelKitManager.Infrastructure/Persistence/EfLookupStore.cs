using Microsoft.EntityFrameworkCore;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Entities;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class EfLookupStore<TLookup> : ILookupStore<TLookup>
    where TLookup : LookupEntity, new()
{
    private readonly IDbContextFactory<ModelKitManagerDbContext> _dbContextFactory;

    public EfLookupStore(IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task<IReadOnlyList<TLookup>> ListAsync(
        bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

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
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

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

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var trimmedName = name.Trim();

        return await dbContext.Set<TLookup>()
            .AsNoTracking()
            .AnyAsync(
                lookup => EF.Functions.Collate(lookup.Name, "NOCASE") == trimmedName
                    && (!excludingId.HasValue || lookup.Id != excludingId.Value),
                cancellationToken);
    }

    public async Task<TLookup> AddAsync(
        TLookup lookup,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentException.ThrowIfNullOrWhiteSpace(lookup.Name);

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = new TLookup();
        dbContext.Entry(entity).CurrentValues.SetValues(lookup);
        entity.Id = 0;
        entity.Name = lookup.Name.Trim();
        entity.CreatedAt = default;
        entity.UpdatedAt = default;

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

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.Set<TLookup>()
            .SingleOrDefaultAsync(existingLookup => existingLookup.Id == lookup.Id, cancellationToken);

        if (entity is null)
        {
            return false;
        }

        var createdAt = entity.CreatedAt;
        dbContext.Entry(entity).CurrentValues.SetValues(lookup);
        entity.Id = lookup.Id;
        entity.Name = lookup.Name.Trim();
        entity.CreatedAt = createdAt;

        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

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
