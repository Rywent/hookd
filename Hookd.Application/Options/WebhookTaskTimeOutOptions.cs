namespace Hookd.Application.Options;

public class WebhookTaskTimeOutOptions
{
    public const string SectionName = "WebhookTaskTimeOut";
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
    public TimeSpan MaxTimeout { get; set; } = TimeSpan.FromMinutes(5);
}
