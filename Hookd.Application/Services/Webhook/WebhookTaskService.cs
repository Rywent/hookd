using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using AutoMapper;
using FluentValidation;
using FluentValidation.Results;
using Hookd.Application.DTOs.Requests;
using Hookd.Application.DTOs.Requests.Webhook;
using Hookd.Application.DTOs.Responses;
using Hookd.Application.DTOs.Responses.Webhook;
using Hookd.Application.Enums.Webhook;
using Hookd.Application.Exceptions;
using Hookd.Application.Interfaces;
using Hookd.Application.Interfaces.Webhook;
using Hookd.Application.Mapping.Webhook;
using Hookd.Application.Options;
using Hookd.Domain.Enums.Webhook;
using Hookd.Domain.Interfaces.Webhook;
using Hookd.Domain.Models.Webhook;
using Microsoft.Extensions.Options;

namespace Hookd.Application.Services.Webhook;

public partial class WebhookTaskService(IWebhookTaskRepository taskRepository, IWebhookDeliveryAttemptRepository deliveryAttemptRepository, IMapper mapper, IUnitOfWork unitOfWork,
    IValidator<WebhookTaskAddRequest> validator, IHttpClientFactory httpClientFactory, IWebhookResponseBodyStorage responseBodyStorage,
    IValidator<PaginationRequest> paginationValidator, IOptions<WebhookTaskTimeOutOptions> options,
    WebhookDestinationPolicy destinationPolicy)
    : IWebhookTaskService
{
    /// <inheritdoc/>
    public async Task RecoverInterruptedTasksAsync(TimeSpan retryDelay, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (retryDelay <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(retryDelay), "Retry delay must be greater than zero.");

        var attempts = await deliveryAttemptRepository.GetUnfinishedForInProgressTasksAsync(ct);
        if (attempts.Count == 0)
        {
            return;
        }

        var now = ToDatabasePrecision(DateTime.UtcNow);
        const string errorMessage = "Delivery interrupted; outcome unknown.";

        foreach (var attempt in attempts)
        {
            ct.ThrowIfCancellationRequested();
            var webhookTask = attempt.WebhookTask;
            
            // Close at recovery time; the actual send outcome and completion time are unknown.
            attempt.FinishedAt = now;
            attempt.IsSuccess = false;
            attempt.StatusCode = null;
            attempt.DurationMs = null;
            attempt.ResponseBodyStorageKey = null;
            attempt.ResponseBodySizeBytes = null;
            attempt.ResponseBodyError = null;
            attempt.ErrorMessage = errorMessage;

            webhookTask.UpdatedAt = now;
            webhookTask.WorkerId = null;
            webhookTask.LastStatusCode = null;
            webhookTask.LastResponseBodyStorageKey = null;
            webhookTask.LastResponseBodySizeBytes = null;
            webhookTask.LastError = errorMessage;
            webhookTask.SuccessAt = null;
            webhookTask.FailureAt = null;
            webhookTask.NextAttemptAt = null;

            if (webhookTask.AttemptCount >= webhookTask.MaxAttempts)
            {
                webhookTask.Status = HookStatus.Failed;
                webhookTask.FailureAt = now;
            }
            else
            {
                webhookTask.Status = HookStatus.Retrying;
                webhookTask.NextAttemptAt = now.Add(retryDelay);
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<WebhookTaskResponse> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var webhookTask = await taskRepository.GetByIdAsync(id, ct);
        if (webhookTask == null)
        {
            throw new NotFoundException(nameof(WebhookTask), id);
        }
        return mapper.Map<WebhookTaskResponse>(webhookTask);
    }

    public async Task<PagedResponse<WebhookTaskDeliveryResponse>> GetAttemptsByDateAsync(DateOnly date, PaginationRequest pagination, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(pagination);
        await paginationValidator.ValidateAndThrowAsync(pagination, ct);

        if (date == DateOnly.MaxValue)
            throw new ValidationException([new ValidationFailure(nameof(date), "Date must be earlier than 9999-12-31.")]);

        var skip = (pagination.Page - 1) * pagination.PageSize;
        var (attempts, totalCount) = await deliveryAttemptRepository.GetAttemptsByDateAsync(date, skip, pagination.PageSize, ct);
        return new PagedResponse<WebhookTaskDeliveryResponse>
        {
            Items = mapper.Map<IReadOnlyList<WebhookTaskDeliveryResponse>>(attempts),
            Page = pagination.Page,
            PageSize = pagination.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<PagedResponse<WebhookTaskDeliveryResponse>> GetAttemptsByTaskIdAndDateAsync(Guid webhookTaskId, DateOnly date,
        PaginationRequest pagination, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(pagination);
        await paginationValidator.ValidateAndThrowAsync(pagination, ct);

        if (date == DateOnly.MaxValue)
            throw new ValidationException([new ValidationFailure(nameof(date), "Date must be earlier than 9999-12-31.")]);

        var webhookTask = await taskRepository.GetByIdAsync(webhookTaskId, ct);
        if (webhookTask == null)
        {
            throw new NotFoundException(nameof(WebhookTask), webhookTaskId);
        }

        var skip = (pagination.Page - 1) * pagination.PageSize;
        var (attempts, totalCount) = await deliveryAttemptRepository.GetAttemptsByTaskIdAndDateAsync(webhookTaskId, date, skip, pagination.PageSize, ct);
        return new PagedResponse<WebhookTaskDeliveryResponse>
        {
            Items = mapper.Map<IReadOnlyList<WebhookTaskDeliveryResponse>>(attempts),
            Page = pagination.Page,
            PageSize = pagination.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<PagedResponse<WebhookTaskDeliveryResponse>> GetAttemptsByTaskIdAsync(Guid webhookId, PaginationRequest pagination, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(pagination);
        await paginationValidator.ValidateAndThrowAsync(pagination, ct);

        var webhookTask = await taskRepository.GetByIdAsync(webhookId, ct);
        if (webhookTask == null)
        {
            throw new NotFoundException(nameof(WebhookTask), webhookId);
        }

        var skip = (pagination.Page - 1) * pagination.PageSize;
        var (attempts, totalCount) = await deliveryAttemptRepository.GetByWebhookTaskIdAsync(webhookId, skip, pagination.PageSize, ct);
        return new PagedResponse<WebhookTaskDeliveryResponse>
        {
            Items = mapper.Map<IReadOnlyList<WebhookTaskDeliveryResponse>>(attempts),
            Page = pagination.Page,
            PageSize = pagination.PageSize,
            TotalCount = totalCount
        };
    }

    private WebhookTaskResponse GetIdempotentResponse(WebhookTask existingTask, WebhookTask requestedTask,
        bool compareTimeout)
    {
        if (existingTask.EventType != requestedTask.EventType ||
            existingTask.TargetUrl != requestedTask.TargetUrl ||
            existingTask.Payload != requestedTask.Payload ||
            !WebhookHeadersMapping.AreEqual(existingTask.Headers, requestedTask.Headers) ||
            !MediaTypeHeaderValue.Parse(existingTask.ContentType)
                .Equals(MediaTypeHeaderValue.Parse(requestedTask.ContentType)) ||
            existingTask.HttpMethod != requestedTask.HttpMethod ||
            existingTask.MaxAttempts != requestedTask.MaxAttempts ||
            existingTask.ScheduleTime != requestedTask.ScheduleTime ||
            (compareTimeout && existingTask.DeliveryTimeout != requestedTask.DeliveryTimeout))
        {
            throw new IdempotencyConflictException(requestedTask.IdempotencyKey!);
        }

        return mapper.Map<WebhookTaskResponse>(existingTask);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<WebhookTaskResponse>> GetReadyToProcessAsync(int batchSize, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        DateTime now = ToDatabasePrecision(DateTime.UtcNow);
        var webhookTasks = await taskRepository.GetReadyToProcessAsync(batchSize, now, ct);
        return mapper.Map<IReadOnlyList<WebhookTaskResponse>>(webhookTasks);
    }


    public async Task<Stream> GetResponseBodyAsync(Guid attemptId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var webhookAttempt = await deliveryAttemptRepository.GetByIdAsync(attemptId, ct);
        if(webhookAttempt == null)
            throw new NotFoundException(nameof(WebhookDeliveryAttempt), attemptId);
        
        var storageKey = webhookAttempt.ResponseBodyStorageKey;
        
        if (storageKey is null)
            throw new NotFoundException($"Response body for attempt '{attemptId}' is not available.");
        
        var stream = await responseBodyStorage.OpenReadAsync(storageKey, ct);
        
        if(stream == null)
            throw new NotFoundException($"Cannot read file {storageKey}.");
        
        return stream;
    }
     
    /// <inheritdoc/>
    public async Task<WebhookTaskResponse> AddAsync(WebhookTaskAddRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ct.ThrowIfCancellationRequested();
        await validator.ValidateAndThrowAsync(request, ct);

        if (destinationPolicy.IsBlocked(new Uri(request.TargetUrl, UriKind.Absolute)))
            throw new ValidationException([new ValidationFailure(nameof(request.TargetUrl),
                "Destination is blocked by configuration.")]);

        var settings = options.Value;

        var webhookTask = mapper.Map<WebhookTask>(request);
        // Normalize before comparing requests that reuse an idempotency key.
        var contentType = MediaTypeHeaderValue.Parse(request.ContentType);
        contentType.MediaType = contentType.MediaType!.ToLowerInvariant();
        contentType.CharSet = "utf-8";
        webhookTask.ContentType = contentType.ToString();
        webhookTask.MaxAttempts = request.MaxAttempts == 0 ? 3 : request.MaxAttempts;
        webhookTask.ScheduleTime = request.ScheduleTime.HasValue
            ? ToDatabasePrecision(request.ScheduleTime.Value) : null;

        webhookTask.DeliveryTimeout = request.DeliveryTimeout ?? settings.Timeout;

        if (webhookTask.IdempotencyKey is not null)
        {
            var existingTask = await taskRepository.GetByIdempotencyKeyAsync(webhookTask.IdempotencyKey, ct);
            if (existingTask is not null)
            {
                return GetIdempotentResponse(existingTask, webhookTask, compareTimeout: request.DeliveryTimeout.HasValue);
            }
        }

        var now = ToDatabasePrecision(DateTime.UtcNow);
        webhookTask.CreatedAt = now;
        webhookTask.UpdatedAt = now;
        webhookTask.Status = HookStatus.Pending;
        webhookTask.AttemptCount = 0;

        await taskRepository.AddAsync(webhookTask, ct);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DuplicateIdempotencyKeyException exception)
            when (exception.IdempotencyKey == webhookTask.IdempotencyKey)
        {
            // Another request may have created the task after our initial lookup.
            var existingTask = await taskRepository.GetByIdempotencyKeyAsync(exception.IdempotencyKey, ct);
            if (existingTask is null)
            {
                throw;
            }

            return GetIdempotentResponse(existingTask, webhookTask, compareTimeout: request.DeliveryTimeout.HasValue);
        }

        return mapper.Map<WebhookTaskResponse>(webhookTask);
    }


    /// <inheritdoc/>
    public async Task<int> ProcessTasksAsync(int batchSize, Guid workerId, TimeSpan retryDelay, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (retryDelay <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(retryDelay), "Retry delay must be greater than zero.");

        DateTime now = ToDatabasePrecision(DateTime.UtcNow);
        
        int processedCount = 0;
        
        var webhookTasks = await taskRepository.GetReadyToProcessAsync(batchSize, now, ct);
        
        if (webhookTasks.Count == 0)
        {
            return 0;
        }

        foreach (var webhookTask in webhookTasks)
        {
            if (await ProcessTaskAsync(webhookTask, workerId, retryDelay, ct))
            {
                processedCount++;
            }
        }
        return processedCount;
    }

    private async Task<bool> ProcessTaskAsync(WebhookTask webhookTask, Guid workerId, TimeSpan retryDelay, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        WebhookDeliveryAttempt attempt;
        // Claim and attempt creation must commit together so failed preparation releases ownership.
        await using (var transaction = await unitOfWork.BeginTransactionAsync(ct))
        {
            var claimTime = ToDatabasePrecision(DateTime.UtcNow);
            var claimed = await taskRepository.TryClaimAsync(webhookTask.Id, workerId, claimTime, ct);
            if (claimed == 0)
            {
                return false;
            }
            
            // ExecuteUpdate bypasses tracking; refresh state changed since candidate selection.
            await taskRepository.ReloadAsync(webhookTask, ct);

            var now = ToDatabasePrecision(DateTime.UtcNow);
            webhookTask.UpdatedAt = now;
            webhookTask.Status = HookStatus.InProgress;
            webhookTask.NextAttemptAt = null;
            webhookTask.AttemptCount++;

            attempt = new WebhookDeliveryAttempt
            {
                WebhookTaskId = webhookTask.Id,
                AttemptNumber = webhookTask.AttemptCount,
                StartedAt = now
            };

            await deliveryAttemptRepository.AddAsync(attempt, ct);
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        // Do not hold database locks while waiting for the receiver or response storage.
        // Cancellation after this commit leaves the prepared attempt for startup recovery.
        var result = await SendWebhookAsync(webhookTask, attempt.Id, ct);
        ApplyDeliveryResult(webhookTask, attempt, result, retryDelay);

        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    private static void ApplyDeliveryResult(WebhookTask webhookTask, WebhookDeliveryAttempt attempt,
        WebhookDeliveryResultResponse result, TimeSpan retryDelay)
    {
        var now = ToDatabasePrecision(DateTime.UtcNow);
        var errorMessage = result.ErrorMessage;
        if (!result.IsSuccess && errorMessage is null && result.StatusCode.HasValue)
        {
            errorMessage = $"Receiver returned HTTP {(int)result.StatusCode.Value}.";
        }

        attempt.FinishedAt = now;
        attempt.DurationMs = result.ElapsedMilliseconds;
        attempt.StatusCode = (int?)result.StatusCode;
        attempt.IsSuccess = result.IsSuccess;
        attempt.ErrorMessage = TruncateForStorage(errorMessage, 2000);
        attempt.ResponseBodyError = TruncateForStorage(result.ResponseBodyError, 2000);
        attempt.ResponseBodyStorageKey = result.StoredBody?.StorageKey;
        attempt.ResponseBodySizeBytes = result.StoredBody?.SizeBytes;

        webhookTask.UpdatedAt = now;
        webhookTask.WorkerId = null;
        webhookTask.LastStatusCode = attempt.StatusCode;
        webhookTask.LastError = attempt.ErrorMessage;
        webhookTask.LastResponseBodyStorageKey = attempt.ResponseBodyStorageKey;
        webhookTask.LastResponseBodySizeBytes = attempt.ResponseBodySizeBytes;
        webhookTask.NextAttemptAt = null;
        webhookTask.SuccessAt = null;
        webhookTask.FailureAt = null;

        if (result.IsSuccess)
        {
            webhookTask.Status = HookStatus.Succeeded;
            webhookTask.SuccessAt = now;
            return;
        }

        var statusCode = (int?)result.StatusCode;
        var canRetry = result.ErrorKind is WebhookDeliveryErrorKind.Network or WebhookDeliveryErrorKind.Timeout ||
                       statusCode is 408 or 429 or >= 500 and <= 599;

        if (canRetry && webhookTask.AttemptCount < webhookTask.MaxAttempts)
        {
            webhookTask.Status = HookStatus.Retrying;
            webhookTask.NextAttemptAt = now.Add(retryDelay);
            return;
        }

        webhookTask.Status = HookStatus.Failed;
        webhookTask.FailureAt = now;
    }

    private static string? TruncateForStorage(string? value, int maxLength)
    {
        if (value is null || value.Length <= maxLength)
        {
            return value;
        }

        // Keep UTF-16 surrogate pairs intact when truncating response text.
        var length = char.IsHighSurrogate(value[maxLength - 1]) && char.IsLowSurrogate(value[maxLength])
            ? maxLength - 1 : maxLength;
        return value[..length];
    }
    
    /// <inheritdoc/>
    public async Task<WebhookDeliveryResultResponse> SendWebhookAsync(WebhookTask webhookTask, Guid attemptId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(webhookTask);
        ct.ThrowIfCancellationRequested();

        // A stored task may have been allowed before the configuration changed.
        if (destinationPolicy.IsBlocked(new Uri(webhookTask.TargetUrl, UriKind.Absolute)))
        {
            return new WebhookDeliveryResultResponse
            {
                ErrorKind = WebhookDeliveryErrorKind.BlockedDestination,
                ErrorMessage = "Destination is blocked by configuration."
            };
        }

        using var httpClient = httpClientFactory.CreateClient();
        
        using var deliveryCts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        using var request = new HttpRequestMessage(
            new HttpMethod(webhookTask.HttpMethod),
            webhookTask.TargetUrl
        );
        
        request.Content = new StringContent(
            webhookTask.Payload,
            Encoding.UTF8,
            MediaTypeHeaderValue.Parse(webhookTask.ContentType)
        );
        

        foreach (var (key, value) in WebhookHeadersMapping.FromJson(webhookTask.Headers))
        {
            request.Headers.Add(key, value);
        }
        
        deliveryCts.CancelAfter(webhookTask.DeliveryTimeout);
        var stopwatch = Stopwatch.StartNew();
        
        try
        {
            using var response = await httpClient.SendAsync(request,
                HttpCompletionOption.ResponseHeadersRead, deliveryCts.Token);

            StoredBodyResponse? stored = null;
            string? responseBodyError = null;

            // Once headers are received, body capture must not erase the delivery outcome.
            try
            {
                await using var body = await response.Content.ReadAsStreamAsync(deliveryCts.Token);
                stored = await responseBodyStorage.SaveAsync(attemptId, body, deliveryCts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                responseBodyError = deliveryCts.IsCancellationRequested
                    ? "Response body capture exceeded the delivery timeout."
                    : "Response body capture was canceled.";
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException)
            {
                ct.ThrowIfCancellationRequested();
                responseBodyError = exception.Message;
            }
            
            stopwatch.Stop();
            
            return new WebhookDeliveryResultResponse
            {
                StatusCode = response.StatusCode,
                StoredBody = stored,
                ResponseBodyError = responseBodyError,
                ErrorKind = WebhookDeliveryErrorKind.None,
                ElapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds 
            };
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            stopwatch.Stop();
            
            return new WebhookDeliveryResultResponse
            {
                ErrorMessage = ex.Message,
                ErrorKind = WebhookDeliveryErrorKind.Timeout,
                ElapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds
            };
        }
        catch (HttpRequestException ex)
        {
            stopwatch.Stop();
            
            return new WebhookDeliveryResultResponse
            {
                StatusCode = ex.StatusCode,
                ErrorMessage = ex.Message,
                ErrorKind = WebhookDeliveryErrorKind.Network,
                ElapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds
            };
        }
    }
    

    
    /// <summary>
    /// Matches PostgreSQL's microsecond precision for idempotency checks.
    /// </summary>
    private static DateTime ToDatabasePrecision(DateTime value)
    {
        var excessTicks = value.Ticks % TimeSpan.TicksPerMicrosecond;

        return value.AddTicks(-excessTicks);
    }
}
