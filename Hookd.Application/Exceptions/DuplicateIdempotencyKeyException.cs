using Hookd.Domain.Models.Webhook;

namespace Hookd.Application.Exceptions;

/// <summary>
/// Internal signal used to re-read a task after a database unique-key race.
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
