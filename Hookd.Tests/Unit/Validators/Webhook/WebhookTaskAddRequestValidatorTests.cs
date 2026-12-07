using Hookd.Application.DTOs.Requests.Webhook;
using Hookd.Application.Options;
using Hookd.Application.Validators.Webhook;
using Microsoft.Extensions.Options;

namespace Hookd.Tests.Unit.Validators.Webhook;

public class WebhookTaskAddRequestValidatorTests
{
    private static WebhookTaskAddRequestValidator CreateValidator(WebhookTaskTimeOutOptions? settings = null)
        => new(Options.Create(settings ?? new WebhookTaskTimeOutOptions()));

    private static WebhookTaskAddRequest CreateValidRequest()
    {
        return new WebhookTaskAddRequest
        {
            EventType = "order.created",
            TargetUrl = "https://test.com/webhook",
            Payload = "{}",
            ContentType = "application/json",
            Headers = null,
            HttpMethod = "POST",
            MaxAttempts = 3,
            IdempotencyKey = null,
            ScheduleTime = null
        };
    }
    
    #region EventType tests
    public static IEnumerable<object[]> EventTypeLengthData()
    {
        yield return [new string('a', 97) + ".b", true];
        yield return [new string('a', 98) + ".b", true ];
        yield return [new string('a', 99) + ".b", false ];
    }

    [Theory]
    [InlineData("order.created", true)]
    [InlineData("order.item.updated", true)]
    [InlineData("order_1.created", true)]
    [InlineData("order.created2", true)]
    [InlineData("Order.created", false)]
    [InlineData("order..created", false)]
    [InlineData("order", false)]
    [InlineData(".order.created", false)]
    [InlineData("order.created.", false)]
    [InlineData("1order.created", false)]
    [InlineData("order-created", false)]
    [InlineData("order created", false)]
    [InlineData("order.created\n", false)]
    [InlineData("order.Created", false)]
    [InlineData("order.1created", false)]
    [InlineData("order._created", false)]
    [InlineData("a.b", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData(" ", false)]
    [MemberData(nameof(EventTypeLengthData))]
    public void Validate_ShouldAcceptOnlyValidEventTypes(string? eventType, bool expectedIsValid)
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.EventType = eventType!;
        
        var result = validator.Validate(request);
        
        Assert.Equal(expectedIsValid, result.IsValid);
        
        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(WebhookTaskAddRequest.EventType), error.PropertyName);
        }
    }
    
    #endregion
    
    #region TargetUrl tests

    public static IEnumerable<object[]> TargetUrlLengthData()
    {
        const string prefix = "https://test.com/";

        yield return [prefix + new string('a', 2047 - prefix.Length), true];
        yield return [prefix + new string('a', 2048 - prefix.Length), true];
        yield return [prefix + new string('a', 2049 - prefix.Length), false];
    }
    
    [Theory]
    [InlineData("https://test.com/webhook", true)]
    [InlineData("http://test.com/webhook", true)]
    [InlineData("ftp://test.com/webhook", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("/webhook", false)]
    [InlineData("test.com/webhook", false)]
    [InlineData("webhook", false)]
    [InlineData("https://", false)]
    [InlineData("https://test .com", false)]
    [InlineData("not-a-url", false)]
    [InlineData("https://test.com:8080/webhook", true)]
    [InlineData("https://test.com/webhook?id=123", true)]
    [InlineData("http://127.0.0.1:5000/webhook", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData(" ", false)]
    [MemberData(nameof(TargetUrlLengthData))]
    public void Validate_ShouldAcceptOnlyValidTargetUrl(string? targetUrl, bool expectedIsValid)
    {
        var validator = CreateValidator();
        
        var request = CreateValidRequest();
        request.TargetUrl = targetUrl!;
        
        var result = validator.Validate(request);
        Assert.Equal(expectedIsValid, result.IsValid);
        
        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(WebhookTaskAddRequest.TargetUrl), error.PropertyName);
        }
    }
    
    #endregion

    #region Payload tests

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData("\t\r\n", false)]
    [InlineData("{}", true)]
    [InlineData("{\"orderId\":123}", true)]
    [InlineData("true", true)]
    [InlineData("plain text", true)]
    public void Validate_ShouldRequireNonEmptyPayload(string? payload, bool expectedIsValid)
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.Payload = payload!;

        var result = validator.Validate(request);

        Assert.Equal(expectedIsValid, result.IsValid);

        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(WebhookTaskAddRequest.Payload), error.PropertyName);
        }
    }

    #endregion

    #region ContentType tests

    public static IEnumerable<object[]> ContentTypeLengthData()
    {
        const string prefix = "application/json; charset=utf-8; profile=";

        yield return [prefix + new string('a', 255 - prefix.Length), true];
        yield return [prefix + new string('a', 256 - prefix.Length), true];
        yield return [prefix + new string('a', 257 - prefix.Length), false];
    }

    public static IEnumerable<object[]> NormalizedContentTypeLengthData()
    {
        const string prefix = "application/json; profile=";
        const string charset = "; charset=utf-8";

        yield return [prefix + new string('a', 255 - prefix.Length - charset.Length), true];
        yield return [prefix + new string('a', 256 - prefix.Length - charset.Length), true];
        yield return [prefix + new string('a', 257 - prefix.Length - charset.Length), false];
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData("application/json", true)]
    [InlineData("text/plain", true)]
    [InlineData("application/xml", true)]
    [InlineData("application/json; charset=utf-8", true)]
    [InlineData("application/json; charset=UTF-8", true)]
    [InlineData("text/plain; charset=\"utf-8\"", true)]
    [InlineData("application/json; profile=hookd", true)]
    [InlineData("json", false)]
    [InlineData("application/", false)]
    [InlineData("*/*", false)]
    [InlineData("application/*", false)]
    [InlineData("application/*+json", false)]
    [InlineData("application/json; charset=utf-16", false)]
    [InlineData("application/json; charset=windows-1251", false)]
    [InlineData("application/json; charset=utf8", false)]
    [InlineData("application/json; charset=", false)]
    [InlineData("application/json\r", false)]
    [InlineData("application/json\n", false)]
    [InlineData("application/json\r\nX-Test: injected", false)]
    [MemberData(nameof(ContentTypeLengthData))]
    public void Validate_ShouldAcceptOnlyValidContentTypes(string? contentType, bool expectedIsValid)
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.ContentType = contentType!;

        var result = validator.Validate(request);

        Assert.Equal(expectedIsValid, result.IsValid);

        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(WebhookTaskAddRequest.ContentType), error.PropertyName);
        }
    }

    [Theory]
    [MemberData(nameof(NormalizedContentTypeLengthData))]
    public void Validate_ShouldLimitContentTypeLengthAfterAddingUtf8(string contentType, bool expectedIsValid)
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.ContentType = contentType;

        var result = validator.Validate(request);

        Assert.Equal(expectedIsValid, result.IsValid);

        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(WebhookTaskAddRequest.ContentType), error.PropertyName);
        }
    }

    #endregion

    #region Headers tests

    [Fact]
    public void Validate_ShouldAcceptEmptyHeaders()
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.Headers = new Dictionary<string, string>();

        var result = validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("X-Request-Id", "request-123", true)]
    [InlineData("Authorization", "Bearer test-token", true)]
    [InlineData("Accept", "application/json", true)]
    [InlineData("X-Empty", "", true)]
    [InlineData("", "value", false)]
    [InlineData(" ", "value", false)]
    [InlineData("X Bad", "value", false)]
    [InlineData("X-Test:Other", "value", false)]
    [InlineData("X-Test\r\nInjected", "value", false)]
    [InlineData("X-Test", null, false)]
    [InlineData("X-Test", "value\rInjected", false)]
    [InlineData("X-Test", "value\nInjected", false)]
    [InlineData("X-Test", "value\r\nX-Other: injected", false)]
    public void Validate_ShouldAcceptOnlyValidHeaders(string headerName, string? headerValue, bool expectedIsValid)
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.Headers = new Dictionary<string, string>
        {
            [headerName] = headerValue!
        };

        var result = validator.Validate(request);

        Assert.Equal(expectedIsValid, result.IsValid);

        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal($"{nameof(WebhookTaskAddRequest.Headers)}[0]", error.PropertyName);
        }
    }

    [Theory]
    [InlineData("Content-Type", "application/json")]
    [InlineData("Content-Length", "10")]
    [InlineData("Host", "example.com")]
    [InlineData("Connection", "keep-alive")]
    [InlineData("Transfer-Encoding", "chunked")]
    [InlineData("Trailer", "X-Checksum")]
    [InlineData("Upgrade", "websocket")]
    [InlineData("Keep-Alive", "timeout=5")]
    [InlineData("TE", "trailers")]
    [InlineData("Proxy-Connection", "keep-alive")]
    [InlineData("Proxy-Authorization", "Basic dGVzdA==")]
    [InlineData("Proxy-Authenticate", "Basic realm=\"test\"")]
    [InlineData("content-type", "application/json")]
    [InlineData("HOST", "example.com")]
    [InlineData("tRaNsFeR-eNcOdInG", "chunked")]
    public void Validate_ShouldRejectManagedHeaders(string headerName, string headerValue)
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.Headers = new Dictionary<string, string>
        {
            [headerName] = headerValue
        };

        var result = validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal($"{nameof(WebhookTaskAddRequest.Headers)}[0]", error.PropertyName);
    }

    [Fact]
    public void Validate_ShouldRejectHeaderNamesDifferingOnlyByCase()
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.Headers = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["X-Request-Id"] = "first",
            ["x-request-id"] = "second"
        };

        var result = validator.Validate(request);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(WebhookTaskAddRequest.Headers), error.PropertyName);
    }

    #endregion

    #region HttpMethod tests

    public static IEnumerable<object[]> HttpMethodLengthData()
    {
        yield return [new string('A', 9), true];
        yield return [new string('A', 10), true];
        yield return [new string('A', 11), false];
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData("GET", true)]
    [InlineData("POST", true)]
    [InlineData("PATCH", true)]
    [InlineData("DELETE", true)]
    [InlineData("PROPFIND", true)]
    [InlineData("post", true)]
    [InlineData("GET POST", false)]
    [InlineData("GET/POST", false)]
    [InlineData("PÖST", false)]
    [InlineData("POST\r\nX-Test: injected", false)]
    [MemberData(nameof(HttpMethodLengthData))]
    public void Validate_ShouldAcceptOnlyValidHttpMethods(string? httpMethod, bool expectedIsValid)
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.HttpMethod = httpMethod!;

        var result = validator.Validate(request);

        Assert.Equal(expectedIsValid, result.IsValid);

        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(WebhookTaskAddRequest.HttpMethod), error.PropertyName);
        }
    }

    #endregion

    #region MaxAttempts tests

    [Theory]
    [InlineData(int.MinValue, false)]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(int.MaxValue, true)]
    public void Validate_ShouldAcceptOnlyNonNegativeMaxAttempts(int maxAttempts, bool expectedIsValid)
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.MaxAttempts = maxAttempts;

        var result = validator.Validate(request);

        Assert.Equal(expectedIsValid, result.IsValid);

        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(WebhookTaskAddRequest.MaxAttempts), error.PropertyName);
        }
    }

    #endregion

    #region IdempotencyKey tests

    public static IEnumerable<object[]> IdempotencyKeyLengthData()
    {
        yield return [new string('a', 99), true];
        yield return [new string('a', 100), true];
        yield return [new string('a', 101), false];
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData("\t\r\n", false)]
    [InlineData("a", true)]
    [InlineData("order-created-123", true)]
    [MemberData(nameof(IdempotencyKeyLengthData))]
    public void Validate_ShouldAcceptOnlyValidOptionalIdempotencyKeys(string? idempotencyKey, bool expectedIsValid)
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.IdempotencyKey = idempotencyKey;

        var result = validator.Validate(request);

        Assert.Equal(expectedIsValid, result.IsValid);

        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(WebhookTaskAddRequest.IdempotencyKey), error.PropertyName);
        }
    }

    #endregion

    #region DeliveryTimeout tests

    [Theory]
    [InlineData(null, true)]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5000, true)]
    [InlineData(30000, true)]
    [InlineData(300000, true)]
    [InlineData(300001, false)]
    public void Validate_ShouldAcceptOnlyTimeoutsWithinConfiguredRange(int? milliseconds, bool expectedIsValid)
    {
        var validator = CreateValidator();
        var request = CreateValidRequest();
        request.DeliveryTimeout = milliseconds.HasValue ? TimeSpan.FromMilliseconds(milliseconds.Value) : null;

        var result = validator.Validate(request);

        Assert.Equal(expectedIsValid, result.IsValid);
        if (!expectedIsValid)
        {
            Assert.Equal(nameof(WebhookTaskAddRequest.DeliveryTimeout), Assert.Single(result.Errors).PropertyName);
        }
    }

    [Theory]
    [InlineData(4999, true)]
    [InlineData(5000, true)]
    [InlineData(5001, false)]
    public void Validate_ShouldUseConfiguredMaximumTimeout(int milliseconds, bool expectedIsValid)
    {
        var validator = CreateValidator(new WebhookTaskTimeOutOptions
        {
            Timeout = TimeSpan.FromSeconds(2), MaxTimeout = TimeSpan.FromSeconds(5)
        });
        var request = CreateValidRequest();
        request.DeliveryTimeout = TimeSpan.FromMilliseconds(milliseconds);

        var result = validator.Validate(request);

        Assert.Equal(expectedIsValid, result.IsValid);
        if (!expectedIsValid)
        {
            Assert.Equal(nameof(WebhookTaskAddRequest.DeliveryTimeout), Assert.Single(result.Errors).PropertyName);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10001)]
    public void Validate_ShouldRejectFractionalMilliseconds(long ticks)
    {
        var validator = CreateValidator();
        var request = CreateValidRequest();
        request.DeliveryTimeout = TimeSpan.FromTicks(ticks);

        var result = validator.Validate(request);

        Assert.Equal(nameof(WebhookTaskAddRequest.DeliveryTimeout), Assert.Single(result.Errors).PropertyName);
    }

    #endregion

    #region ScheduleTime tests

    public static IEnumerable<object?[]> ScheduleTimeData()
    {
        yield return [null, true];
        yield return [new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc), true];
        yield return [new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Local), false];
        yield return [new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Unspecified), false];
        yield return [new DateTime(2020, 1, 1, 12, 0, 0, DateTimeKind.Utc), true];
    }

    [Theory]
    [MemberData(nameof(ScheduleTimeData))]
    public void Validate_ShouldAcceptOnlyOptionalUtcScheduleTimes(DateTime? scheduleTime, bool expectedIsValid)
    {
        var validator = CreateValidator();

        var request = CreateValidRequest();
        request.ScheduleTime = scheduleTime;

        var result = validator.Validate(request);

        Assert.Equal(expectedIsValid, result.IsValid);

        if (!expectedIsValid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(WebhookTaskAddRequest.ScheduleTime), error.PropertyName);
        }
    }

    #endregion
}
