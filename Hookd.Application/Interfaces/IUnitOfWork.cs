namespace Hookd.Application.Interfaces;

/// <summary>
/// All participating repositories must share the same unit of work instance.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// The caller owns the transaction; disposal without commit rolls it back.
    /// </summary>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct = default);

    /// <summary>
    /// Flushes tracked changes. An explicit transaction still requires a separate commit.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
