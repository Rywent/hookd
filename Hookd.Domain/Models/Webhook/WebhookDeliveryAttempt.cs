namespace Hookd.Domain.Models.Webhook;


/// <summary>
/// All attempt timestamps are UTC.
/// </summary>
public class WebhookDeliveryAttempt
{
    public Guid Id { get; set; }

    public Guid WebhookTaskId { get; set; }

    public WebhookTask WebhookTask { get; set; } = null!;

    /// <summary>
    /// Starts at one within each task.
    /// </summary>
    public int AttemptNumber { get; set; }

    /// <summary>
    /// Null when no status was recorded; the receiver may still have accepted the request.
    /// </summary>
    public int? StatusCode { get; set; }

    /// <summary>
    /// False also covers interrupted attempts whose delivery outcome is unknown.
    /// </summary>
    public bool IsSuccess { get; set; }

    public string? ErrorMessage { get; set; }

    /// <summary>
    /// A response capture failure does not change the recorded HTTP delivery outcome.
    /// </summary>
    public string? ResponseBodyError { get; set; }

    /// <inheritdoc cref="WebhookTask.LastResponseBodyStorageKey"/>
    public string? ResponseBodyStorageKey { get; set; }

    /// <inheritdoc cref="WebhookTask.LastResponseBodySizeBytes"/>
    public long? ResponseBodySizeBytes { get; set; }

    /// <summary>
    /// Set during preparation, before the HTTP request starts.
    /// </summary>
    public DateTime StartedAt { get; set; }

    /// <summary>
    /// Recovery uses its own timestamp here; the actual request completion time may be unknown.
    /// </summary>
    public DateTime? FinishedAt { get; set; }

    /// <summary>
    /// Includes reading and storing the response; null when the elapsed time is unknown.
    /// </summary>
    public double? DurationMs { get; set; }
}
