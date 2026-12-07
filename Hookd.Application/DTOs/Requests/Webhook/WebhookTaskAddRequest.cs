namespace Hookd.Application.DTOs.Requests.Webhook;

public class WebhookTaskAddRequest
{
    /// <summary>
    /// A lowercase, dot-separated event name, such as order.created.
    /// </summary>
    public string EventType { get; set; } = string.Empty;
    
    public string TargetUrl { get; set; } = string.Empty;

    public string Payload { get; set; } = string.Empty;

    /// <summary>
    /// Body text is always UTF-8; an explicit charset must also be UTF-8.
    /// </summary>
    public string ContentType { get; set; } = "application/json";

    /// <summary>
    /// Names must be unique ignoring case. Content and transport headers are controlled by the sender.
    /// </summary>
    public Dictionary<string, string>? Headers { get; set; }

    public string? IdempotencyKey { get; set; }

    /// <summary>
    /// Null selects the configured default at creation. Uses whole milliseconds.
    /// </summary>
    public TimeSpan? DeliveryTimeout { get; set; }

    public string HttpMethod { get; set; } = "POST";

    /// <summary>
    /// Zero selects three attempts; positive values include the first send.
    /// </summary>
    public int MaxAttempts { get; set; }
    
    /// <summary>
    /// Must be UTC; null means no scheduling delay.
    /// </summary>
    public DateTime? ScheduleTime { get; set; }
}
