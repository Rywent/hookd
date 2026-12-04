
using Hookd.Application.DTOs.Responses.Webhook;
using Hookd.Application.Interfaces.Webhook;
using Hookd.Infrastructure.Option;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hookd.Infrastructure.Storage;

public partial class FileWebhookResponseBodyStorage(
    IOptions<ResponseBodyStorageOptions> options,
    ILogger<FileWebhookResponseBodyStorage> logger) : IWebhookResponseBodyStorage
{
    /// <inheritdoc/>
    public async Task<StoredBodyResponse> SaveAsync(Guid attemptId, Stream body, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var settings = options.Value;

        if (string.IsNullOrWhiteSpace(settings.RootPath))
            throw new InvalidOperationException(
                "ResponseBodyStorage:RootPath must be specified.");

        var storageKey = $"{attemptId}.body";
        var path = Path.Combine(
            settings.RootPath,
            storageKey
        );

        Directory.CreateDirectory(settings.RootPath);
        
        // The final file name must never expose a partially copied body.
        var tempPath = path + ".tmp";

        try
        {
            long sizeBytes;

            await using (var fileStream = new FileStream(
                             tempPath,
                             FileMode.Create,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 8192,
                             useAsync: true))
            {
                await body.CopyToAsync(fileStream, ct);

                sizeBytes = fileStream.Length;
            }

            // Close before renaming; open handles can block the move on Windows.
            File.Move(tempPath, path);

            LogResponseBodySaved(logger, attemptId, storageKey, sizeBytes);

            return new StoredBodyResponse
            {
                StorageKey = storageKey,
                SizeBytes = sizeBytes
            };
        }
        catch (Exception exception)
        {
            if (exception is OperationCanceledException && ct.IsCancellationRequested)
            {
                LogResponseBodySaveCancelled(logger, attemptId);
            }
            else
            {
                LogResponseBodySaveFailed(logger, attemptId, exception);
            }

            try
            {
                File.Delete(tempPath);
            }
            catch (Exception ex) when (
                ex is IOException or UnauthorizedAccessException)
            {
                LogResponseBodyCleanupFailed(logger, attemptId, storageKey, ex);
            }

            throw;
        }
        
    }

}
