using Hookd.API.Options;
using Hookd.Application.Interfaces.Webhook;
using Microsoft.Extensions.Options;

namespace Hookd.API.BackgroundServices.webhook;

public partial class WebhookDeliveryBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<WebhookDeliveryOptions> options,
    ILogger<WebhookDeliveryBackgroundService> logger) : BackgroundService
{

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var settings = options.Value;

        List<Task> workers = new List<Task>();
        
        LogDeliveryServiceStarting(logger, settings.WorkerCount, settings.BatchSize, settings.IdleDelay, settings.RetryDelay);

        try
        {
            await RecoverInterruptedTasksAsync(settings.RetryDelay, ct);

            using var workersCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

            for (int i = 0; i < settings.WorkerCount; i++)
            {
                Task execution = RunWorkerAsync(workersCts);
                workers.Add(execution);
            }

            await Task.WhenAll(workers);
        }
        finally
        {
            LogDeliveryServiceStopped(logger);
        }
        
    }

    private async Task RunWorkerAsync(CancellationTokenSource workersCts)
    {
        var ct = workersCts.Token;
        ct.ThrowIfCancellationRequested();
        
        var settings = options.Value;
        var workerId = Guid.NewGuid();
        try
        {
            LogWorkerStarted(logger, workerId);

            while (!ct.IsCancellationRequested)
            {
                var processedCount = await RunBatchAsync(settings.BatchSize, workerId, settings.RetryDelay, ct);

                if (processedCount == 0)
                {
                    await Task.Delay(settings.IdleDelay, ct);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogWorkerFailed(logger, workerId, exception);

            // WhenAll does not cancel sibling loops when one fails.
            workersCts.Cancel();
            throw;
        }
        finally
        {
            LogWorkerStopped(logger, workerId);
        }
    }

    private async Task<int> RunBatchAsync(int batchSize, Guid workerId, TimeSpan retryDelay, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        
        // The hosted service is a singleton; each batch needs its own scoped DbContext.
        await using var scope = scopeFactory.CreateAsyncScope();

        var service = scope.ServiceProvider.GetRequiredService<IWebhookTaskService>();

        var processedCount = await service.ProcessTasksAsync(batchSize, workerId, retryDelay, ct);
        
        return processedCount;
    }
    
    private async Task RecoverInterruptedTasksAsync(TimeSpan retryDelay, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            var service = scope.ServiceProvider
                .GetRequiredService<IWebhookTaskService>();

            await service.RecoverInterruptedTasksAsync(retryDelay, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogStartupRecoveryFailed(logger, exception);
            throw;
        }
    }
}
