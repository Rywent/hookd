namespace Hookd.Application.Interfaces;

// A database transaction opened by the current unit of work.
public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}
