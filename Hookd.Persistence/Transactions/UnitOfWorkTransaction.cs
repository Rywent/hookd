using Hookd.Application.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hookd.Persistence.Transactions;

internal sealed class UnitOfWorkTransaction(IDbContextTransaction transaction) : IUnitOfWorkTransaction
{
    /// <inheritdoc/>
    public Task CommitAsync(CancellationToken ct = default) => transaction.CommitAsync(ct);

    /// <inheritdoc/>
    public Task RollbackAsync(CancellationToken ct = default) => transaction.RollbackAsync(ct);

    public ValueTask DisposeAsync() => transaction.DisposeAsync();
}
