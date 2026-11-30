using Hookd.Application.DTOs.Responses.Webhook;

namespace Hookd.Application.Interfaces.Webhook;

public interface IWebhookResponseBodyStorage
{
    /// <summary>
    /// A successful result must refer to the complete body, never a partial copy.
    /// </summary>
    /// <param name="body">The caller retains ownership of the stream; saving must leave it open.</param>
    Task<StoredBodyResponse> SaveAsync(Guid attemptId, Stream body ,CancellationToken ct = default);
}
