using Hookd.Application.Options;
using Hookd.Application.Services.Webhook;
using Microsoft.Extensions.Options;

namespace Hookd.Tests.Unit.Application.Services.Webhook;

public class WebhookDestinationPolicyTests
{
    [Theory]
    [InlineData("http://api:8080", "http://api:8080/orders", true)]
    [InlineData("http://api:8080", "http://API:8080/health?check=true", true)]
    [InlineData("http://api:8080", "http://api.:8080/orders", true)]
    [InlineData("http://api.:8080", "http://api:8080/orders", true)]
    [InlineData("http://api:8080", "https://api:8080/orders", false)]
    [InlineData("http://api:8080", "http://api:9000/orders", false)]
    [InlineData("http://api:8080", "http://other:8080/orders", false)]
    [InlineData("http://api:8080", "http://api.example.com:8080/orders", false)]
    [InlineData("http://api:8080", "http://api:8080@other/orders", false)]
    [InlineData("http://api", "http://api:80/orders", true)]
    [InlineData("https://api:443/", "https://api/orders", true)]
    [InlineData("https://bücher.example", "https://xn--bcher-kva.example/orders", true)]
    [InlineData("http://[::1]:8080", "http://[0:0:0:0:0:0:0:1]:8080/orders", true)]
    [InlineData("http://127.0.0.1:8080", "http://localhost:8080/orders", false)]
    public void IsBlocked_ShouldCompareOrigin(string blockedOrigin, string destination, bool expected)
    {
        var policy = new WebhookDestinationPolicy(Options.Create(new WebhookDestinationOptions
        {
            BlockedOrigins = [blockedOrigin]
        }));

        Assert.Equal(expected, policy.IsBlocked(new Uri(destination)));
    }

    [Fact]
    public void IsBlocked_ShouldCheckAllConfiguredOrigins()
    {
        var policy = new WebhookDestinationPolicy(Options.Create(new WebhookDestinationOptions
        {
            BlockedOrigins = ["http://other:8080", "http://api:8080"]
        }));

        Assert.True(policy.IsBlocked(new Uri("http://api:8080/orders")));
    }

    [Fact]
    public void IsBlocked_ShouldAllowDestinationWhenListIsEmpty()
    {
        var policy = new WebhookDestinationPolicy(Options.Create(new WebhookDestinationOptions()));

        Assert.False(policy.IsBlocked(new Uri("http://api:8080/orders")));
    }

    [Fact]
    public void IsBlocked_ShouldRejectRelativeUri()
    {
        var policy = new WebhookDestinationPolicy(Options.Create(new WebhookDestinationOptions()));

        Assert.Throws<ArgumentException>(() => policy.IsBlocked(new Uri("orders", UriKind.Relative)));
    }

    [Fact]
    public void IsBlocked_ShouldRejectNull()
    {
        var policy = new WebhookDestinationPolicy(Options.Create(new WebhookDestinationOptions()));

        Assert.Throws<ArgumentNullException>(() => policy.IsBlocked(null!));
    }
}
