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
}
