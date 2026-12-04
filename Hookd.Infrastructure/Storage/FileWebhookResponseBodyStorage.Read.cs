namespace Hookd.Infrastructure.Storage;

public partial class FileWebhookResponseBodyStorage
{
    /// <inheritdoc/>
    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);

        if (storageKey.Length != 41 ||
            !storageKey.EndsWith(".body", StringComparison.Ordinal) ||
            !Guid.TryParseExact(storageKey.AsSpan(0, 36), "D", out var attemptId))
        {
            throw new ArgumentException("Storage key must use the '<guid>.body' format.", nameof(storageKey));
        }

        var settings = options.Value;

        if (string.IsNullOrWhiteSpace(settings.RootPath))
            throw new InvalidOperationException(
                "ResponseBodyStorage:RootPath must be specified.");

        var path = Path.Combine(settings.RootPath, storageKey);

        try
        {
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.Read, bufferSize: 8192, useAsync: true);

            LogResponseBodyOpened(logger, attemptId, storageKey);
            return Task.FromResult<Stream?>(stream);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            LogResponseBodyMissing(logger, attemptId, storageKey);
            return Task.FromResult<Stream?>(null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogResponseBodyOpenFailed(logger, attemptId, storageKey, exception);
            throw;
        }
    }
}
