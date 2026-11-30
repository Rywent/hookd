namespace Hookd.Application.Enums.Webhook;

/// <summary>
/// Classifies transport failures independently of HTTP status codes.
/// </summary>
public enum WebhookDeliveryErrorKind
{
    None,

    Network,

    Timeout
}
