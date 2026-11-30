using Hookd.Domain.Models.Webhook;

namespace Hookd.Domain.Interfaces.Webhook;

/// <summary>
/// Changes are staged for the shared unit of work, except atomic claims.
/// Delete counts indicate matched entities, not committed database writes.
/// </summary>
public interface IWebhookTaskRepository
{
    Task<WebhookTask?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Replaces tracked values with database values, discarding unsaved changes.
    /// </summary>
    Task ReloadAsync(WebhookTask task, CancellationToken ct = default);

    Task<WebhookTask?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default);

    /// <summary>
    /// Returns tracked, due Pending or Retrying tasks, oldest first. Selection does not claim them.
    /// </summary>
    Task<IReadOnlyList<WebhookTask>> GetReadyToProcessAsync(int batchSize, DateTime utcNow,
        CancellationToken ct = default);

    /// <summary>
    /// Claims a still-eligible task with one conditional update. Executes immediately
    /// and participates in the current transaction, if present.
    /// </summary>
    /// <returns>1 when claimed; 0 if missing, ineligible, or already claimed.</returns>
    Task<int> TryClaimAsync(Guid taskId, Guid workerId, DateTime utcNow, CancellationToken ct = default);

    Task<WebhookTask> AddAsync(WebhookTask task, CancellationToken ct = default);

    Task<int> DeleteAsync(Guid id, CancellationToken ct = default);
}
