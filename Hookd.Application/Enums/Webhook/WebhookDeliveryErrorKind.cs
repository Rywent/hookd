namespace Hookd.Application.Enums.Webhook;

public enum WebhookDeliveryErrorKind
{
    /// <summary>
    /// No transport or policy error; the HTTP status may still indicate failure.
    /// </summary>
    None,

    Network,

    Timeout,

    BlockedDestination
}
