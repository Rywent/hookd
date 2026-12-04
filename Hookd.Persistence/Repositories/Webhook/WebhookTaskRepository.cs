using Hookd.Domain.Enums.Webhook;
using Hookd.Domain.Interfaces.Webhook;
using Hookd.Domain.Models.Webhook;
using Microsoft.EntityFrameworkCore;

namespace Hookd.Persistence.Repositories.Webhook;

public class WebhookTaskRepository(HookdDbContext dbContext) : IWebhookTaskRepository
{
    public async Task<WebhookTask?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        return await dbContext.WebhookTasks
            .FindAsync([id], ct);
    }

    /// <inheritdoc/>
    public async Task ReloadAsync(WebhookTask task, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        await dbContext.Entry(task).ReloadAsync(ct);
    }

    public async Task<WebhookTask?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        return await dbContext.WebhookTasks
            .SingleOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, ct);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<WebhookTask>> GetReadyToProcessAsync(int batchSize, DateTime utcNow,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        return await dbContext.WebhookTasks
            .AsTracking()
            .Where(x => x.AttemptCount < x.MaxAttempts)
            .Where(x =>
                (x.Status == HookStatus.Pending &&
                 (x.ScheduleTime == null || x.ScheduleTime <= utcNow)) ||
                (x.Status == HookStatus.Retrying &&
                 x.NextAttemptAt != null && x.NextAttemptAt <= utcNow))
            .Where(x => x.WorkerId == null)
            .OrderBy(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .Take(batchSize)
            .ToListAsync(ct);
    }

    /// <inheritdoc/>
    public async Task<int> TryClaimAsync(Guid taskId, Guid workerId, DateTime utcNow, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        return await dbContext.WebhookTasks
            .Where(x => x.Id == taskId)
            .Where(x => x.WorkerId == null)
            .Where(x => x.AttemptCount < x.MaxAttempts)
            .Where(x =>
                (x.Status == HookStatus.Pending &&
                 (x.ScheduleTime == null || x.ScheduleTime <= utcNow)) ||
                (x.Status == HookStatus.Retrying &&
                 x.NextAttemptAt != null && x.NextAttemptAt <= utcNow))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.WorkerId, workerId),
                ct);


    }

    public async Task<WebhookTask> AddAsync(WebhookTask task, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var createdTask = await dbContext.WebhookTasks.AddAsync(task, ct);
        return createdTask.Entity;
    }

    public async Task<int> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var task = await dbContext.WebhookTasks.FindAsync([id], ct);
        if (task is null)
        {
            return 0;
        }

        dbContext.WebhookTasks.Remove(task);
        return 1;
    }
}
