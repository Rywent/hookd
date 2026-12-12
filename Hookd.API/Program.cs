using FluentValidation;
using Hookd.API.Authentication;
using Hookd.API.BackgroundServices.webhook;
using Hookd.API.Extensions;
using Hookd.API.Options;
using Hookd.Application.Interfaces;
using Hookd.Application.Interfaces.Webhook;
using Hookd.Application.Mapping.Webhook;
using Hookd.Application.Options;
using Hookd.Application.Services.Webhook;
using Hookd.Application.Validators.Webhook;
using Hookd.Domain.Interfaces.Webhook;
using Hookd.Infrastructure.Option;
using Hookd.Infrastructure.Storage;
using Hookd.Persistence;
using Hookd.Persistence.Repositories.Webhook;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

try
{
    Log.Information("Starting application...");

    var builder = WebApplication.CreateBuilder(args);
    builder.Configuration.AddKeyPerFile("/run/secrets", optional: true);
    var configuration = builder.Configuration;

    builder.Host.UseSerilog((context, services, loggerConfiguration) => loggerConfiguration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services));

    builder.Services.AddControllers();
    builder.Services.AddOpenApi();

    builder.Services.AddSingleton<IValidateOptions<WebhookDestinationOptions>, WebhookDestinationOptionsValidator>();
    builder.Services.AddOptions<WebhookDestinationOptions>()
        .Bind(configuration.GetSection(WebhookDestinationOptions.SectionName))
        .ValidateOnStart();

    builder.Services.AddOptions<WebhookDeliveryOptions>()
        .Bind(configuration.GetSection(WebhookDeliveryOptions.SectionName))
        .Validate(settings => settings.WorkerCount > 0, "WorkerCount must be greater than zero.")
        .Validate(settings => settings.BatchSize > 0, "BatchSize must be greater than zero.")
        .Validate(settings => settings.IdleDelay > TimeSpan.Zero, "IdleDelay must be greater than zero.")
        .Validate(settings => settings.RetryDelay > TimeSpan.Zero, "RetryDelay must be greater than zero.")
        .ValidateOnStart();

    builder.Services.AddOptions<ResponseBodyStorageOptions>()
        .Bind(configuration.GetSection(ResponseBodyStorageOptions.SectionName))
        .Validate(settings => !string.IsNullOrWhiteSpace(settings.RootPath),
            "ResponseBodyStorage:RootPath must be specified.")
        .Validate(settings => settings.MaxResponseBodyBytes > 0,
            "ResponseBodyStorage:MaxResponseBodyBytes must be greater than zero.")
        .ValidateOnStart();

    builder.Services.AddOptions<WebhookTaskTimeOutOptions>()
        .Bind(configuration.GetSection(WebhookTaskTimeOutOptions.SectionName))
        .Validate(settings => settings.Timeout > TimeSpan.Zero, "Timeout must be greater than zero.")
        .Validate(settings => settings.MaxTimeout > TimeSpan.Zero, "MaxTimeout must be greater than zero.")
        .Validate(settings => settings.Timeout <= settings.MaxTimeout, "Timeout must not exceed MaxTimeout.")
        .Validate(settings => settings.Timeout.Ticks % TimeSpan.TicksPerMillisecond == 0 &&
                              settings.MaxTimeout.Ticks % TimeSpan.TicksPerMillisecond == 0,
            "Timeout values must use whole milliseconds.")
        .ValidateOnStart();

    builder.Services.AddOptions<ApiKeyOptions>()
        .Bind(configuration.GetSection(ApiKeyOptions.SectionName))
        .Validate(settings => !string.IsNullOrWhiteSpace(settings.Key) && settings.Key.Length >= 32,
            "ApiKey:Key must contain at least 32 characters. Generate a random key with ApiKeyProvider.")
        .ValidateOnStart();

    builder.Services.AddSingleton<ApiKeyProvider>();
    builder.Services.AddAuthentication(ApiKeyAuthenticationHandler.SchemeName)
        .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
            ApiKeyAuthenticationHandler.SchemeName, _ => { });
    builder.Services.AddAuthorization();

    // Redirects can change the destination and forward caller-supplied headers.
    // Receiver cookies must not leak into unrelated deliveries.
    builder.Services.AddHttpClient(Options.DefaultName)
        .ConfigureHttpClient(client =>
            client.Timeout = Timeout.InfiniteTimeSpan)
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        });

    builder.Services.AddHealthChecks();

    builder.Services.AddAutoMapper(cfg =>
    {
        cfg.AddProfile<WebhookTaskProfile>();
    });

    builder.Services.AddValidatorsFromAssemblyContaining<WebhookTaskAddRequestValidator>();

    var connectionString = configuration.GetConnectionString("DefaultConnection");

    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Connection string 'DefaultConnection' is not configured.");
    }

    builder.Services.AddDbContext<HookdDbContext>(options =>
    {
        options.UseNpgsql(connectionString);
    });

    builder.Services.AddScoped<IWebhookTaskRepository, WebhookTaskRepository>();
    builder.Services.AddScoped<IWebhookDeliveryAttemptRepository, WebhookDeliveryAttemptRepository>();

    builder.Services.AddSingleton<WebhookDestinationPolicy>();
    builder.Services.AddScoped<IWebhookTaskService, WebhookTaskService>();

    // A second context would not contain the changes tracked by the repositories.
    builder.Services.AddScoped<IUnitOfWork>(provider =>
        provider.GetRequiredService<HookdDbContext>());

    builder.Services.AddScoped<IWebhookResponseBodyStorage, FileWebhookResponseBodyStorage>();

    builder.Services.AddHostedService<WebhookDeliveryBackgroundService>();

    var app = builder.Build();

    // Validate configuration before applying database migrations.
    _ = app.Services.GetRequiredService<IOptions<WebhookDestinationOptions>>().Value;
    _ = app.Services.GetRequiredService<IOptions<ApiKeyOptions>>().Value;
    _ = app.Services.GetRequiredService<IOptions<WebhookTaskTimeOutOptions>>().Value;
    _ = app.Services.GetRequiredService<IOptions<ResponseBodyStorageOptions>>().Value;

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }

    app.UseGlobalExceptionHandler();
    if (configuration.GetValue("HttpsRedirection:Enabled", true))
    {
        app.UseHttpsRedirection();
    }
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapHealthChecks("/health");
    app.MapControllers();
    
    using (var scope = app.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<HookdDbContext>();
        dbContext.Database.Migrate();
    }

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}
