namespace NovaMart.SharedKernel;

// REPOSITORY PATTERN: business code asks for objects and does not care where they are stored.
// SOLID - ISP (Interface Segregation): read and write contracts are split,
// so a read-only consumer is not forced to depend on Add/Update/Delete.
public interface IReadRepository<TEntity, in TId>
    where TEntity : AggregateRoot<TId>   // GENERIC CONSTRAINT
    where TId : notnull
{
    Task<TEntity?> GetByIdAsync(TId id, CancellationToken ct);
}

// INTERFACE INHERITANCE: a full repository is a read repository plus writes.
public interface IRepository<TEntity, in TId> : IReadRepository<TEntity, TId>
    where TEntity : AggregateRoot<TId>
    where TId : notnull
{
    // async/await: Task means "the result arrives later"; the thread is not blocked meanwhile.
    Task AddAsync(TEntity entity, CancellationToken ct);
    Task UpdateAsync(TEntity entity, CancellationToken ct);
    Task DeleteAsync(TEntity entity, CancellationToken ct);
}
