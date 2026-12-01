using Microsoft.Extensions.Logging;

namespace Hookd.API.Extensions;

public static partial class ApiExtensions
{
    [LoggerMessage(
        EventId = 4001,
        Level = LogLevel.Error,
        Message = "Unhandled exception processing HTTP {RequestMethod}. Trace ID {TraceId}")]
    private static partial void LogUnhandledRequestException(
        ILogger logger, string requestMethod, string traceId, Exception exception);
}
