using Hookd.Application.DTOs.Responses.Webhook;

namespace Hookd.Application.Interfaces.Webhook;

public interface IWebhookResponseBodyStorage
{
    Task<StoredBodyResponse> SaveAsync(Guid attemptId, Stream body ,CancellationToken ct = default);
}
