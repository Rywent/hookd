namespace Hookd.Application.Options;

public class WebhookDestinationOptions
{
    public const string SectionName = "WebhookDestinations";
    public string[] BlockedOrigins { get; set; } = [];
}