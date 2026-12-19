using EgeUltra.Core.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace EgeUltra.Storage.Repositories;

public sealed class EfRepository<T> : IRepository<T> where T : class, IEntity
{
    private readonly EgeDbContext _context;

    public EfRepository(EgeDbContext context) => _context = context;

    public async Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.Set<T>().FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

    public async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await _context.Set<T>().ToListAsync(cancellationToken);

    public async Task AddAsync(T entity, CancellationToken cancellationToken = default) =>
        await _context.Set<T>().AddAsync(entity, cancellationToken);

    public Task UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        var entry = _context.Entry(entity);
        if (entry.State == EntityState.Detached)
            _context.Set<T>().Update(entity);
        else if (entry.State is EntityState.Unchanged or EntityState.Modified)
            entry.State = EntityState.Modified;

        // Update must not turn a newly added entity with a client-generated key into
        // an UPDATE. Doing so makes SaveChanges expect a row that does not exist yet.
        return Task.CompletedTask;
    }

    public Task DeleteAsync(T entity, CancellationToken cancellationToken = default)
    {
        _context.Set<T>().Remove(entity);
        return Task.CompletedTask;
    }
}
