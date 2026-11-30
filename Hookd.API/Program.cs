using FluentValidation;
using Hookd.API.BackgroundServices.webhook;
using Hookd.API.Extensions;
using Hookd.API.Options;
using Hookd.Application.Interfaces;
using Hookd.Application.Interfaces.Webhook;
using Hookd.Application.Mapping.Webhook;
using Hookd.Application.Services.Webhook;
using Hookd.Application.Validators.Webhook;
using Hookd.Domain.Interfaces.Webhook;
using Hookd.Infrastructure.Option;
using Hookd.Infrastructure.Storage;
using Hookd.Persistence;
using Hookd.Persistence.Repositories.Webhook;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

builder.Services.AddOpenApi();

builder.Services.AddOptions<WebhookDeliveryOptions>()
    .Bind(builder.Configuration.GetSection(WebhookDeliveryOptions.SectionName))
    .Validate(settings => settings.WorkerCount > 0, "WorkerCount must be greater than zero.")
    .Validate(settings => settings.BatchSize > 0, "BatchSize must be greater than zero.")
    .Validate(settings => settings.IdleDelay > TimeSpan.Zero, "IdleDelay must be greater than zero.")
    .ValidateOnStart();

builder.Services.AddValidatorsFromAssemblyContaining<WebhookTaskAddRequestValidator>();
// Redirects can change the destination and forward caller-supplied headers.
// Receiver cookies must not leak into unrelated deliveries.
builder.Services.AddHttpClient(Options.DefaultName)
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    });

var connectionString = configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
}

builder.Services.AddDbContext<HookdDbContext>(
    options =>
    {
        options.UseNpgsql(connectionString);
    });

builder.Services.AddScoped<IWebhookTaskRepository, WebhookTaskRepository>();
builder.Services.AddScoped<IWebhookDeliveryAttemptRepository, WebhookDeliveryAttemptRepository>();


builder.Services.AddOptions<ResponseBodyStorageOptions>()
    .Bind(builder.Configuration.GetSection(
        ResponseBodyStorageOptions.SectionName))
    .Validate(settings => !string.IsNullOrWhiteSpace(settings.RootPath),
        "ResponseBodyStorage:RootPath must be specified.")
    .ValidateOnStart();




builder.Services.AddAutoMapper(cfg =>
{
    cfg.AddProfile<WebhookTaskProfile>();
});


builder.Services.AddScoped<IWebhookTaskService, WebhookTaskService>();
// A second context would not contain the changes tracked by the repositories.
builder.Services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<HookdDbContext>());
builder.Services.AddScoped<IWebhookResponseBodyStorage, FileWebhookResponseBodyStorage>();

builder.Services.AddHostedService<WebhookDeliveryBackgroundService>();

builder.Services.AddControllers();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseGlobalExceptionHandler();

app.UseHttpsRedirection();

app.MapControllers();

app.Run();
