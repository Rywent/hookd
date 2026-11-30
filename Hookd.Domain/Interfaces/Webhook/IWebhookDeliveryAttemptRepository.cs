using Hookd.Domain.Models.Webhook;

namespace Hookd.Domain.Interfaces.Webhook;

/// <summary>
/// Changes are staged for the shared unit of work.
/// Update and delete counts indicate matched entities, not committed database writes.
/// </summary>
public interface IWebhookDeliveryAttemptRepository
{
    /// <summary>
    /// Includes tracked parent tasks so recovery can update task and attempt in one save.
    /// </summary>
    Task<List<WebhookDeliveryAttempt>> GetUnfinishedForInProgressTasksAsync(CancellationToken ct = default);

    Task<WebhookDeliveryAttempt?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Untracked history ordered by attempt number, then ID.
    /// </summary>
    Task<IReadOnlyList<WebhookDeliveryAttempt>> GetByWebhookTaskIdAsync(Guid webhookTaskId, CancellationToken ct = default);

    Task<WebhookDeliveryAttempt> AddAsync(WebhookDeliveryAttempt attempt, CancellationToken ct = default);

    /// <summary>
    /// Copies scalar attempt fields only; parent task changes are ignored.
    /// </summary>
    Task<int> UpdateAsync(WebhookDeliveryAttempt attempt, CancellationToken ct = default);

    Task<int> DeleteAsync(Guid id, CancellationToken ct = default);
}
