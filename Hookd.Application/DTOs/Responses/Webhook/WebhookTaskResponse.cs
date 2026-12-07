using Hookd.Domain.Enums.Webhook;

namespace Hookd.Application.DTOs.Responses.Webhook;

/// <summary>
/// All response timestamps are UTC.
/// </summary>
public class WebhookTaskResponse
{
    public Guid Id { get; set; }

    public string EventType { get; set; } = string.Empty;
    
    public string TargetUrl { get; set; } = string.Empty;

    public string Payload { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/json; charset=utf-8";

    public Dictionary<string, string> Headers { get; set; } = new();
    
    public string? IdempotencyKey { get; set; }

    public TimeSpan DeliveryTimeout { get; set; }

    public string HttpMethod { get; set; } = "POST";
    
    public HookStatus Status { get; set; }

    /// <inheritdoc cref="Hookd.Domain.Models.Webhook.WebhookTask.AttemptCount"/>
    public int AttemptCount { get; set; }
    
    /// <inheritdoc cref="Hookd.Domain.Models.Webhook.WebhookTask.MaxAttempts"/>
    public int MaxAttempts { get; set; }
    
    public int? LastStatusCode { get; set; }

    public string? LastError { get; set; } = string.Empty;

    /// <inheritdoc cref="Hookd.Domain.Models.Webhook.WebhookTask.LastResponseBodyStorageKey"/>
    public string? LastResponseBodyStorageKey { get; set; }

    /// <inheritdoc cref="Hookd.Domain.Models.Webhook.WebhookTask.LastResponseBodySizeBytes"/>
    public long? LastResponseBodySizeBytes { get; set; }
    
    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? SuccessAt { get; set; }

    public DateTime? FailureAt { get; set; }
    
    /// <inheritdoc cref="Hookd.Domain.Models.Webhook.WebhookTask.NextAttemptAt"/>
    public DateTime? NextAttemptAt { get; set; }
    
    /// <inheritdoc cref="Hookd.Domain.Models.Webhook.WebhookTask.ScheduleTime"/>
    public DateTime? ScheduleTime { get; set; }
    
}
