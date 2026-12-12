using Hookd.Application.Options;
using Microsoft.Extensions.Options;

namespace Hookd.Application.Validators.Webhook;

public class WebhookDestinationOptionsValidator : IValidateOptions<WebhookDestinationOptions>
{
    public ValidateOptionsResult Validate(string? name, WebhookDestinationOptions options)
    {
        if (options.BlockedOrigins is null)
            return ValidateOptionsResult.Fail("WebhookDestinations:BlockedOrigins must be an array.");

        var errors = new List<string>();
        for (var i = 0; i < options.BlockedOrigins.Length; i++)
        {
            if (!Uri.TryCreate(options.BlockedOrigins[i], UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) ||
                uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment))
            {
                errors.Add($"WebhookDestinations:BlockedOrigins:{i} must be an absolute HTTP or HTTPS origin " +
                           "without credentials, a path, query or fragment.");
            }
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
