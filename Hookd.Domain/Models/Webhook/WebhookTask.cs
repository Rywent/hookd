using Hookd.Domain.Enums.Webhook;

namespace Hookd.Domain.Models.Webhook;

/// <summary>
/// All task timestamps are UTC.
/// </summary>
public class WebhookTask
{
    public Guid Id { get; set; }

    /// <summary>
    /// Null when unclaimed. An assigned worker ID does not guarantee the worker is still running.
    /// </summary>
    public Guid? WorkerId { get; set; }

    public string EventType { get; set; } = string.Empty;

    public string TargetUrl { get; set; } = string.Empty;

    public string Payload { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/json; charset=utf-8";

    /// <summary>
    /// A JSON object of request headers.
    /// </summary>
    public string? Headers { get; set; }

    /// <summary>
    /// Deduplicates task creation, not delivery attempts.
    /// </summary>
    public string? IdempotencyKey { get; set; }

    /// <summary>
    /// Per-attempt timeout, including response capture. Uses whole milliseconds.
    /// </summary>
    public TimeSpan DeliveryTimeout { get; set; }

    public string HttpMethod { get; set; } = "POST";

    public HookStatus Status { get; set; }

    /// <summary>
    /// Incremented before sending; interrupted attempts count toward the limit.
    /// </summary>
    public int AttemptCount { get; set; }

    /// <summary>
    /// Includes the first attempt, not just retries.
    /// </summary>
    public int MaxAttempts { get; set; }

    public int? LastStatusCode { get; set; }

    public string? LastError { get; set; }

    /// <summary>
    /// Relative to the response storage root; null if no complete body was saved.
    /// </summary>
    public string? LastResponseBodyStorageKey { get; set; }

    /// <summary>
    /// Null if no complete body was saved; zero denotes an empty file.
    /// </summary>
    public long? LastResponseBodySizeBytes { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? SuccessAt { get; set; }

    public DateTime? FailureAt { get; set; }

    /// <summary>
    /// Null means no retry is scheduled; Retrying tasks require a due value to be selected.
    /// </summary>
    public DateTime? NextAttemptAt { get; set; }

    /// <summary>
    /// Applies only to the first attempt. Null means no scheduling delay.
    /// </summary>
    public DateTime? ScheduleTime { get; set; }

    public List<WebhookDeliveryAttempt> Attempts { get; set; } = new();

}
