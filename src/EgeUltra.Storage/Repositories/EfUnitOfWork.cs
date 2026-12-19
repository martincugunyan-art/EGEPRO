using System.Collections.Concurrent;
using EgeUltra.Core.Abstractions;

namespace EgeUltra.Storage.Repositories;

public sealed class EfUnitOfWork : IUnitOfWork
{
    private readonly EgeDbContext _context;
    private readonly ConcurrentDictionary<Type, object> _repositories = new();

    public EfUnitOfWork(EgeDbContext context) => _context = context;

    public IRepository<T> Repository<T>() where T : class, IEntity =>
        (IRepository<T>)_repositories.GetOrAdd(typeof(T), _ => new EfRepository<T>(_context));

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);
}
