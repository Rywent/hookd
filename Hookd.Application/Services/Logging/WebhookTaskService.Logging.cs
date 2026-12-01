using Microsoft.Extensions.Logging;

namespace Hookd.Application.Services.Webhook;

public partial class WebhookTaskService
{
    #region Task management
    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Information,
        Message = "Webhook task {TaskId} created")]
    private static partial void LogTaskCreated(
        ILogger logger, Guid taskId);

    [LoggerMessage(
        EventId = 1002,
        Level = LogLevel.Debug,
        Message = "Webhook task {TaskId} was not found")]
    private static partial void LogTaskNotFound(
        ILogger logger, Guid taskId);

    #endregion

    #region Idempotency
    [LoggerMessage(
        EventId = 1003,
        Level = LogLevel.Debug,
        Message = "Existing webhook task {TaskId} reused through idempotency")]
    private static partial void LogIdempotentTaskReused(
        ILogger logger, Guid taskId);

    [LoggerMessage(
        EventId = 1004,
        Level = LogLevel.Warning,
        Message = "Idempotency conflict for webhook task {TaskId}")]
    private static partial void LogIdempotencyConflict(
        ILogger logger, Guid taskId);
    
    #endregion

    #region Task processing

    [LoggerMessage(
        EventId = 1005,
        Level = LogLevel.Debug,
        Message = "Found {TaskCount} webhook tasks ready for processing")]
    private static partial void LogReadyTasksFound(
        ILogger logger, int taskCount);

    [LoggerMessage(
        EventId = 1006,
        Level = LogLevel.Debug,
        Message = "Worker {WorkerId} processed {ProcessedCount} webhook tasks")]
    private static partial void LogBatchProcessed(
        ILogger logger, Guid workerId, int processedCount);

    [LoggerMessage(
        EventId = 1007,
        Level = LogLevel.Debug,
        Message = "Webhook task {TaskId} claimed by worker {WorkerId}")]
    private static partial void LogTaskClaimed(
        ILogger logger, Guid taskId, Guid workerId);

    [LoggerMessage(
        EventId = 1008,
        Level = LogLevel.Debug,
        Message = "Worker {WorkerId} could not claim webhook task {TaskId}")]
    private static partial void LogTaskClaimFailed(
        ILogger logger, Guid taskId, Guid workerId);

    #endregion

    #region Delivery

    [LoggerMessage(
        EventId = 1009,
        Level = LogLevel.Debug,
        Message = "Starting delivery attempt {AttemptId} for webhook task {TaskId}. Attempt {AttemptNumber} of {MaxAttempts}")]
    private static partial void LogDeliveryStarted(
        ILogger logger, Guid attemptId, Guid taskId,
        int attemptNumber, int maxAttempts);

    [LoggerMessage(
        EventId = 1010,
        Level = LogLevel.Information,
        Message = "Webhook task {TaskId} delivered successfully. Attempt {AttemptId}, HTTP {StatusCode}, duration {DurationMs} ms")]
    private static partial void LogDeliverySucceeded(
        ILogger logger, Guid taskId, Guid attemptId,
        int? statusCode, double durationMs);

    [LoggerMessage(
        EventId = 1011,
        Level = LogLevel.Warning,
        Message = "Delivery attempt {AttemptId} for webhook task {TaskId} failed. Next attempt scheduled at {NextAttemptAt}")]
    private static partial void LogDeliveryRetryScheduled(
        ILogger logger, Guid attemptId, Guid taskId,
        DateTime nextAttemptAt);

    [LoggerMessage(
        EventId = 1012,
        Level = LogLevel.Warning,
        Message = "Webhook task {TaskId} permanently failed after {AttemptCount} attempts. HTTP status: {StatusCode}")]
    private static partial void LogDeliveryFailed(
        ILogger logger, Guid taskId, int attemptCount,
        int? statusCode);
    
    #endregion
    
    #region Delivery exceptions

    [LoggerMessage(
        EventId = 1013,
        Level = LogLevel.Warning,
        Message = "Delivery attempt {AttemptId} for webhook task {TaskId} timed out")]
    private static partial void LogDeliveryTimeout(
        ILogger logger, Guid attemptId, Guid taskId,
        Exception exception);

    [LoggerMessage(
        EventId = 1014,
        Level = LogLevel.Warning,
        Message = "Network error during delivery attempt {AttemptId} for webhook task {TaskId}")]
    private static partial void LogDeliveryNetworkError(
        ILogger logger, Guid attemptId, Guid taskId,
        Exception exception);
    
    #endregion

    #region Recovery

    [LoggerMessage(
        EventId = 1015,
        Level = LogLevel.Warning,
        Message = "Found {AttemptCount} interrupted delivery attempts")]
    private static partial void LogInterruptedAttemptsFound(
        ILogger logger, int attemptCount);

    [LoggerMessage(
        EventId = 1016,
        Level = LogLevel.Warning,
        Message = "Interrupted webhook task {TaskId} recovered. Next attempt scheduled at {NextAttemptAt}")]
    private static partial void LogInterruptedTaskRetryScheduled(
        ILogger logger, Guid taskId, DateTime nextAttemptAt);

    [LoggerMessage(
        EventId = 1017,
        Level = LogLevel.Warning,
        Message = "Interrupted webhook task {TaskId} marked as failed. Attempt limit reached")]
    private static partial void LogInterruptedTaskFailed(
        ILogger logger, Guid taskId);

    [LoggerMessage(
        EventId = 1018,
        Level = LogLevel.Information,
        Message = "Recovery completed. Recovered {AttemptCount} interrupted delivery attempts")]
    private static partial void LogRecoveryCompleted(
        ILogger logger, int attemptCount);
    
    #endregion
}