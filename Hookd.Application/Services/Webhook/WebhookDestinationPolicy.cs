using Hookd.Application.Options;
using Microsoft.Extensions.Options;

namespace Hookd.Application.Services.Webhook;

/// <summary>
/// Blocks configured origins without resolving DNS aliases or restricting private networks.
/// </summary>
public class WebhookDestinationPolicy(IOptions<WebhookDestinationOptions> options)
{
    public bool IsBlocked(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!url.IsAbsoluteUri)
            throw new ArgumentException("Destination must be an absolute URI.", nameof(url));

        var settings = options.Value;
        foreach (var origin in settings.BlockedOrigins)
        {
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
            {
                throw new InvalidOperationException("BlockedOrigins contains an invalid origin.");
            }

            if (url.Scheme.Equals(uri.Scheme, StringComparison.OrdinalIgnoreCase) &&
                url.IdnHost.TrimEnd('.').Equals(uri.IdnHost.TrimEnd('.'), StringComparison.OrdinalIgnoreCase) &&
                url.Port == uri.Port)
            {
                return true;
            }
        }

        return false;
    }
}
