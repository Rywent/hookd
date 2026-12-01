namespace Hookd.API.Options;

public class WebhookDeliveryOptions
{
    public const string SectionName = "WebhookDelivery";

    /// <summary>
    /// Limits candidates read per loop; it does not set HTTP concurrency.
    /// </summary>
    public int BatchSize { get; set; } = 5;

    /// <summary>
    /// Per-process concurrency; each loop sends one request at a time.
    /// </summary>
    public int WorkerCount { get; set; } = 1;
    
    public TimeSpan IdleDelay { get; set; } = TimeSpan.FromSeconds(5);
}
