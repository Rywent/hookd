using Microsoft.Extensions.Logging;

namespace Hookd.Infrastructure.Storage;

public partial class FileWebhookResponseBodyStorage
{
    [LoggerMessage(
        EventId = 3001,
        Level = LogLevel.Debug,
        Message = "Response body saved for attempt {AttemptId}. Storage key {StorageKey}, size {SizeBytes} bytes")]
    private static partial void LogResponseBodySaved(
        ILogger logger, Guid attemptId, string storageKey, long sizeBytes);

    [LoggerMessage(
        EventId = 3002,
        Level = LogLevel.Error,
        Message = "Could not save response body for attempt {AttemptId}")]
    private static partial void LogResponseBodySaveFailed(
        ILogger logger, Guid attemptId, Exception exception);

    [LoggerMessage(
        EventId = 3003,
        Level = LogLevel.Debug,
        Message = "Response body storage cancelled for attempt {AttemptId}")]
    private static partial void LogResponseBodySaveCancelled(
        ILogger logger, Guid attemptId);

    [LoggerMessage(
        EventId = 3004,
        Level = LogLevel.Warning,
        Message = "Could not delete temporary response file for attempt {AttemptId}. Storage key {StorageKey}")]
    private static partial void LogResponseBodyCleanupFailed(
        ILogger logger, Guid attemptId, string storageKey, Exception exception);

    [LoggerMessage(
        EventId = 3005,
        Level = LogLevel.Debug,
        Message = "Response body opened for attempt {AttemptId}. Storage key {StorageKey}")]
    private static partial void LogResponseBodyOpened(
        ILogger logger, Guid attemptId, string storageKey);

    [LoggerMessage(
        EventId = 3006,
        Level = LogLevel.Warning,
        Message = "Response body not found for attempt {AttemptId}. Storage key {StorageKey}")]
    private static partial void LogResponseBodyMissing(
        ILogger logger, Guid attemptId, string storageKey);

    [LoggerMessage(
        EventId = 3007,
        Level = LogLevel.Error,
        Message = "Could not open response body for attempt {AttemptId}. Storage key {StorageKey}")]
    private static partial void LogResponseBodyOpenFailed(
        ILogger logger, Guid attemptId, string storageKey, Exception exception);

    [LoggerMessage(
        EventId = 3008,
        Level = LogLevel.Warning,
        Message = "Response body for attempt {AttemptId} exceeded the limit of {LimitBytes} bytes")]
    private static partial void LogResponseBodyLimitExceeded(
        ILogger logger, Guid attemptId, long limitBytes);
}
