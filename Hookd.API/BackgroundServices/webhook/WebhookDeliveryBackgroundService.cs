using Hookd.API.Options;
using Hookd.Application.Interfaces.Webhook;
using Microsoft.Extensions.Options;

namespace Hookd.API.BackgroundServices.webhook;

public class WebhookDeliveryBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<WebhookDeliveryOptions> options) : BackgroundService
{

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var settings = options.Value;

        List<Task> workers = new List<Task>();
        
        await RecoverInterruptedTasksAsync(ct);

        using var workersCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        
        for (int i = 0; i < settings.WorkerCount; i++)
        {
            Task execution = RunWorkerAsync(workersCts);
            workers.Add(execution);
        }
        
        await Task.WhenAll(workers);
        
    }

    private async Task RunWorkerAsync(CancellationTokenSource workersCts)
    {
        var ct = workersCts.Token;
        ct.ThrowIfCancellationRequested();
        
        var settings = options.Value;
        var workerId = Guid.NewGuid();
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var processedCount = await RunBatchAsync(settings.BatchSize, workerId, ct);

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
        catch
        {
            // WhenAll does not cancel sibling loops when one fails.
            workersCts.Cancel();
            throw;
        }
    }

    private async Task<int> RunBatchAsync(int batchSize, Guid workerId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        
        // The hosted service is a singleton; each batch needs its own scoped DbContext.
        await using var scope = scopeFactory.CreateAsyncScope();

        var service = scope.ServiceProvider.GetRequiredService<IWebhookTaskService>();

        var processedCount = await service.ProcessTasksAsync(batchSize, workerId, ct);
        
        return processedCount;
    }
    
    private async Task RecoverInterruptedTasksAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        
        await using var scope = scopeFactory.CreateAsyncScope();

        var service = scope.ServiceProvider
            .GetRequiredService<IWebhookTaskService>();

        await service.RecoverInterruptedTasksAsync(ct);
    }
}
