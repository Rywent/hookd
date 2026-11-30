namespace Hookd.Application.Interfaces;

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    /// <summary>
    /// Does not flush pending tracked changes; save them before committing.
    /// </summary>
    Task CommitAsync(CancellationToken ct = default);

    /// <summary>
    /// Rolls back database writes but does not restore tracked entity state.
    /// </summary>
    Task RollbackAsync(CancellationToken ct = default);
}
