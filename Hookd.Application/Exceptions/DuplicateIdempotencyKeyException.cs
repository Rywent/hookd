using Hookd.Domain.Models.Webhook;

namespace Hookd.Application.Exceptions;

/// <summary>
/// Allows task creation to recover from an idempotency-key uniqueness race.
/// </summary>
public class DuplicateIdempotencyKeyException : ConflictException
{
    public string IdempotencyKey { get; }

    public DuplicateIdempotencyKeyException(string idempotencyKey, Exception innerException)
        : base(nameof(WebhookTask), nameof(WebhookTask.IdempotencyKey),
            "A task with this idempotency key already exists.", innerException)
    {
        IdempotencyKey = idempotencyKey;
    }
}
