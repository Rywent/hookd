namespace Hookd.Application.DTOs.Responses.Webhook;

public class WebhookTaskDeliveryResponse
{
    public Guid AttemptId { get; set; }

    public Guid WebhookTaskId { get; set; }
    
    public int AttemptNumber { get; set; }
    
    public int? StatusCode { get; set; }
    
    public bool IsSuccess { get; set; }

    public string? ErrorMessage { get; set; }
    public string? ResponseBodyError { get; init; }
    
    public string? ResponseBodyStorageKey { get; set; }
    public long? ResponseBodySizeBytes { get; set; }
    
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public double? DurationMs { get; set; }
}