using Hookd.Application.DTOs.Requests;
using Hookd.Application.DTOs.Requests.Webhook;
using Hookd.Application.DTOs.Responses;
using Hookd.Application.DTOs.Responses.Webhook;
using Hookd.Domain.Models.Webhook;

namespace Hookd.Application.Interfaces.Webhook;

public interface IWebhookTaskService
{
    /// <summary>
    /// Requires exclusive startup access: no other application instance may be processing tasks.
    /// Interrupted attempts still count toward MaxAttempts.
    /// </summary>
    Task RecoverInterruptedTasksAsync(TimeSpan retryDelay, CancellationToken ct = default);

    Task<WebhookTaskResponse> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<PagedResponse<WebhookTaskDeliveryResponse>> GetAttemptsByDateAsync(DateOnly date, PaginationRequest pagination, CancellationToken ct = default);
    Task<PagedResponse<WebhookTaskDeliveryResponse>> GetAttemptsByTaskIdAndDateAsync(Guid webhookTaskId, DateOnly date, PaginationRequest pagination, CancellationToken ct = default);

    /// <summary>
    /// Returns due-task snapshots without reserving them for processing.
    /// </summary>
    Task<IReadOnlyList<WebhookTaskResponse>> GetReadyToProcessAsync(int batchSize, CancellationToken ct = default);

    /// <summary>
    /// Processes tasks sequentially within a batch. The count includes failed deliveries
    /// but excludes tasks that could not be claimed.
    /// </summary>
    /// <remarks>Network errors, timeouts, HTTP 408/429 and 5xx use the configured delay while attempts remain.</remarks>
    Task<int> ProcessTasksAsync(int batchSize, Guid workerId, TimeSpan retryDelay, CancellationToken ct = default);

    /// <summary>
    /// Stores the response as raw bytes without decoding its charset.
    /// Response capture failures are recorded separately from known HTTP delivery outcomes.
    /// </summary>
    Task<WebhookDeliveryResultResponse> SendWebhookAsync(WebhookTask webhookTask, Guid attemptId, CancellationToken ct = default);
    
    /// <summary>
    /// The caller owns the returned stream.
    /// </summary>
    Task<Stream> GetResponseBodyAsync(Guid attemptId, CancellationToken ct = default);

    Task<PagedResponse<WebhookTaskDeliveryResponse>> GetAttemptsByTaskIdAsync(Guid webhookId, PaginationRequest pagination, CancellationToken ct = default);
    
    /// <summary>
    /// Reusing an idempotency key returns the existing task only if normalized creation parameters match.
    /// </summary>
    Task<WebhookTaskResponse> AddAsync(WebhookTaskAddRequest request, CancellationToken ct = default);
}
