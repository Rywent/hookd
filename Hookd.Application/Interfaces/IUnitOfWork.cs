namespace Hookd.Application.Interfaces;

// Saves pending changes and opens transactions in the shared context.
public interface IUnitOfWork
{
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct = default);

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
