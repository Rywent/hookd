using Hookd.Domain.Enums.Webhook;
using Hookd.Domain.Interfaces.Webhook;
using Hookd.Domain.Models.Webhook;
using Microsoft.EntityFrameworkCore;

namespace Hookd.Persistence.Repositories.Webhook;

public class WebhookDeliveryAttemptRepository(HookdDbContext dbContext) : IWebhookDeliveryAttemptRepository
{
    /// <inheritdoc/>
    public async Task<List<WebhookDeliveryAttempt>> GetUnfinishedForInProgressTasksAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        return await dbContext.WebhookDeliveryAttempts
            .Where(w => w.FinishedAt == null && w.WebhookTask.Status == HookStatus.InProgress)
            .Include(w => w.WebhookTask)
            .ToListAsync(ct);
    }

    public async Task<WebhookDeliveryAttempt?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        return await dbContext.WebhookDeliveryAttempts
            .FindAsync([id], ct);
    }

    public async Task<(IReadOnlyList<WebhookDeliveryAttempt> Items, int TotalCount)> GetAttemptsByTaskIdAndDateAsync(Guid webhookTaskId, DateOnly date, int skip, int take, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var startOfDay = date.ToDateTime(
            TimeOnly.MinValue, DateTimeKind.Utc);

        var startOfNextDay = startOfDay.AddDays(1);

        var query = dbContext.WebhookDeliveryAttempts
            .AsNoTracking()
            .Where(w => w.WebhookTaskId == webhookTaskId &&
                        w.StartedAt >= startOfDay &&
                        w.StartedAt < startOfNextDay);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderBy(w => w.AttemptNumber)
            .ThenBy(w => w.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<WebhookDeliveryAttempt> Items, int TotalCount)> GetAttemptsByDateAsync(DateOnly date, int skip, int take, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var startOfDay = date.ToDateTime(
            TimeOnly.MinValue, DateTimeKind.Utc);

        var startOfNextDay = startOfDay.AddDays(1);

        var query = dbContext.WebhookDeliveryAttempts
            .AsNoTracking()
            .Where(w => w.StartedAt >= startOfDay &&
                        w.StartedAt < startOfNextDay);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(w => w.StartedAt)
            .ThenByDescending(w => w.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<WebhookDeliveryAttempt> Items, int TotalCount)> GetByWebhookTaskIdAsync(Guid webhookTaskId,
        int skip, int take, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var query = dbContext.WebhookDeliveryAttempts
            .AsNoTracking()
            .Where(x => x.WebhookTaskId == webhookTaskId);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderBy(x => x.AttemptNumber)
            .ThenBy(x => x.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<WebhookDeliveryAttempt> AddAsync(WebhookDeliveryAttempt attempt, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        await dbContext.WebhookDeliveryAttempts.AddAsync(attempt, ct);
        return attempt;
    }

    /// <inheritdoc/>
    public async Task<int> UpdateAsync(WebhookDeliveryAttempt attempt, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var existingAttempt = await dbContext.WebhookDeliveryAttempts.FindAsync([attempt.Id], ct);
        if (existingAttempt is null)
        {
            return 0;
        }

        dbContext.Entry(existingAttempt).CurrentValues.SetValues(attempt);
        return 1;
    }

    public async Task<int> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var attempt = await dbContext.WebhookDeliveryAttempts.FindAsync([id], ct);
        if (attempt is null)
        {
            return 0;
        }

        dbContext.WebhookDeliveryAttempts.Remove(attempt);
        return 1;
    }
}
