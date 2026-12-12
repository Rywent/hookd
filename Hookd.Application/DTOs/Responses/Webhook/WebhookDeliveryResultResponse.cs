using System.Net;
using Hookd.Application.Enums.Webhook;

namespace Hookd.Application.DTOs.Responses.Webhook;

public class WebhookDeliveryResultResponse
{
    public HttpStatusCode? StatusCode { get; init; }
    
    /// <summary>
    /// Null unless the complete body was saved; an empty response has a zero-byte file.
    /// </summary>
    public StoredBodyResponse? StoredBody { get; init; }

    public string? ErrorMessage { get; init; }

    public string? ResponseBodyError { get; init; }

    public WebhookDeliveryErrorKind ErrorKind { get; init; }
    
    /// <summary>
    /// Includes reading and saving the response body.
    /// </summary>
    public double ElapsedMilliseconds { get; init; }

    public bool IsSuccess => ErrorKind == WebhookDeliveryErrorKind.None && StatusCode.HasValue &&
                             (int)StatusCode.Value >= 200 && (int)StatusCode.Value <= 299;
}
