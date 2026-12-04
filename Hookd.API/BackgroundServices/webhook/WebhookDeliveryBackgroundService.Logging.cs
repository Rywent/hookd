using Microsoft.Extensions.Logging;

namespace Hookd.API.BackgroundServices.webhook;

public partial class WebhookDeliveryBackgroundService
{
    [LoggerMessage(
        EventId = 2001,
        Level = LogLevel.Information,
        Message = "Starting webhook delivery service. Workers {WorkerCount}, batch size {BatchSize}, idle delay {IdleDelay}, retry delay {RetryDelay}")]
    private static partial void LogDeliveryServiceStarting(
        ILogger logger, int workerCount, int batchSize, TimeSpan idleDelay, TimeSpan retryDelay);

    [LoggerMessage(
        EventId = 2002,
        Level = LogLevel.Information,
        Message = "Webhook delivery service stopped")]
    private static partial void LogDeliveryServiceStopped(ILogger logger);

    [LoggerMessage(
        EventId = 2003,
        Level = LogLevel.Information,
        Message = "Webhook delivery worker {WorkerId} started")]
    private static partial void LogWorkerStarted(ILogger logger, Guid workerId);

    [LoggerMessage(
        EventId = 2004,
        Level = LogLevel.Information,
        Message = "Webhook delivery worker {WorkerId} stopped")]
    private static partial void LogWorkerStopped(ILogger logger, Guid workerId);

    [LoggerMessage(
        EventId = 2005,
        Level = LogLevel.Error,
        Message = "Webhook delivery worker {WorkerId} failed. Cancelling remaining workers")]
    private static partial void LogWorkerFailed(
        ILogger logger, Guid workerId, Exception exception);

    [LoggerMessage(
        EventId = 2006,
        Level = LogLevel.Error,
        Message = "Webhook delivery startup recovery failed")]
    private static partial void LogStartupRecoveryFailed(
        ILogger logger, Exception exception);
}
