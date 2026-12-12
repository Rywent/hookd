using Hookd.Application.DTOs.Responses.Webhook;

namespace Hookd.Application.Interfaces.Webhook;

public interface IWebhookResponseBodyStorage
{
    /// <summary>
    /// Saves only complete bodies within the configured size limit.
    /// </summary>
    /// <param name="body">Owned by the caller; left open after saving.</param>
    Task<StoredBodyResponse> SaveAsync(Guid attemptId, Stream body ,CancellationToken ct = default);

    /// <summary>
    /// The caller owns the returned stream; null means the body is missing from storage.
    /// </summary>
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken ct = default);
}
