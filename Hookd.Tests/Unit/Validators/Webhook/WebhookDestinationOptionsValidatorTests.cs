using Hookd.Application.Options;
using Hookd.Application.Services.Webhook;
using Hookd.Application.Validators.Webhook;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hookd.Tests.Unit.Validators.Webhook;

public class WebhookDestinationOptionsValidatorTests
{
    private readonly WebhookDestinationOptionsValidator _validator = new();

    [Theory]
    [InlineData("http://api:8080")]
    [InlineData("https://example.com/")]
    [InlineData("http://127.0.0.1:8080")]
    [InlineData("http://[::1]:8080")]
    [InlineData("https://bücher.example")]
    public void Validate_ShouldAcceptHttpOrigins(string origin)
    {
        var result = _validator.Validate(null, new WebhookDestinationOptions { BlockedOrigins = [origin] });

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("api:8080")]
    [InlineData("/orders")]
    [InlineData("ftp://api")]
    [InlineData("file:///tmp/body")]
    [InlineData("http://user:password@api:8080")]
    [InlineData("http://api:8080/orders")]
    [InlineData("http://api:8080/?page=1")]
    [InlineData("http://api:8080/#fragment")]
    [InlineData("http://api:99999")]
    public void Validate_ShouldRejectInvalidOrigins(string? origin)
    {
        var result = _validator.Validate(null, new WebhookDestinationOptions { BlockedOrigins = [origin!] });

        Assert.True(result.Failed);
        Assert.Contains("BlockedOrigins:0", Assert.Single(result.Failures));
    }

    [Fact]
    public void Validate_ShouldRejectNullList()
    {
        var result = _validator.Validate(null, new WebhookDestinationOptions { BlockedOrigins = null! });

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validate_ShouldAcceptEmptyList()
    {
        Assert.True(_validator.Validate(null, new WebhookDestinationOptions()).Succeeded);
    }

    [Fact]
    public void Validate_ShouldReportEachInvalidEntryWithoutExposingCredentials()
    {
        var result = _validator.Validate(null, new WebhookDestinationOptions
        {
            BlockedOrigins = ["http://api:8080", "http://user:password@api", "http://api/orders"]
        });

        Assert.NotNull(result.Failures);
        var errors = result.Failures.ToArray();
        Assert.Equal(2, errors.Length);
        Assert.Contains("BlockedOrigins:1", errors[0]);
        Assert.Contains("BlockedOrigins:2", errors[1]);
        Assert.DoesNotContain("password", string.Join(" ", errors));
    }

    [Fact]
    public void Options_ShouldRejectInvalidConfigurationBeforePolicyCanBeUsed()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IValidateOptions<WebhookDestinationOptions>, WebhookDestinationOptionsValidator>();
        services.AddOptions<WebhookDestinationOptions>()
            .Configure(settings => settings.BlockedOrigins = ["http://api/orders"])
            .ValidateOnStart();
        services.AddSingleton<WebhookDestinationPolicy>();
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<WebhookDestinationPolicy>().IsBlocked(new Uri("http://api/orders")));
    }
}
