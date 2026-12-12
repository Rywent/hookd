using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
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
using Hookd.Application.Options;
using Hookd.Application.Services.Webhook;
using Hookd.Domain.Enums.Webhook;
using Hookd.Domain.Interfaces.Webhook;
using Hookd.Domain.Models.Webhook;
using Microsoft.Extensions.Options;
using Moq;

namespace Hookd.Tests.Unit.Application.Services.Webhook;

public class WebhookTaskServiceTests
{
    private readonly Mock<IWebhookTaskRepository> _taskRepository = new();

    private readonly Mock<IWebhookDeliveryAttemptRepository> _deliveryAttemptRepository = new();

    private readonly Mock<IMapper> _mapper = new();

    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private readonly Mock<IValidator<WebhookTaskAddRequest>> _validator = new();

    private readonly Mock<IHttpClientFactory> _httpClientFactory = new();

    private readonly Mock<IWebhookResponseBodyStorage> _responseBodyStorage = new();

    private readonly Mock<IValidator<PaginationRequest>> _paginationValidator = new();

    private readonly WebhookTaskTimeOutOptions _settings = new();

    private readonly WebhookDestinationOptions _destinationSettings = new();

    private readonly WebhookTaskService _service;

    private readonly List<Mock<IUnitOfWorkTransaction>> _transactions = [];

    private readonly List<WebhookDeliveryAttempt> _createdAttempts = [];

    public WebhookTaskServiceTests()
    {
        _validator
            .Setup(x => x.ValidateAsync(It.IsAny<IValidationContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _paginationValidator
            .Setup(x => x.ValidateAsync(It.IsAny<IValidationContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _unitOfWork
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        _unitOfWork
            .Setup(x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                var transaction = new Mock<IUnitOfWorkTransaction>();
                transaction.Setup(x => x.CommitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
                transaction.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
                _transactions.Add(transaction);
                return Task.FromResult(transaction.Object);
            });

        _deliveryAttemptRepository
            .Setup(x => x.AddAsync(It.IsAny<WebhookDeliveryAttempt>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WebhookDeliveryAttempt attempt, CancellationToken _) =>
            {
                attempt.Id = Guid.NewGuid();
                _createdAttempts.Add(attempt);
                return attempt;
            });

        _service = new WebhookTaskService(
            _taskRepository.Object,
            _deliveryAttemptRepository.Object,
            _mapper.Object,
            _unitOfWork.Object,
            _validator.Object,
            _httpClientFactory.Object,
            _responseBodyStorage.Object,
            _paginationValidator.Object,
            Options.Create(_settings),
            new WebhookDestinationPolicy(Options.Create(_destinationSettings))
        );
    }
    
    #region GetByIdAsync

    [Fact]
    public async Task GetByIdAsync_ShouldReturnWebhookTaskWhenExists()
    {
        var id = Guid.NewGuid();

        var webhookTask = new WebhookTask
        {
            Id = id
        };

        var expectedResponse = new WebhookTaskResponse
        {
            Id = id
        };

        _taskRepository
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(webhookTask);
        
        _mapper
            .Setup(x => x.Map<WebhookTaskResponse>(webhookTask))
            .Returns(expectedResponse);
        
        var result = await _service.GetByIdAsync(id);
        
        Assert.Same(expectedResponse, result);
        
    }

    [Fact]
    public async Task GetByIdAsync_ShouldThrowNotFoundExceptionWhenMissing()
    {
        var id = Guid.NewGuid();
        
        _taskRepository
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync((WebhookTask?)null);
        
        await Assert.ThrowsAsync<NotFoundException>(
            () => _service.GetByIdAsync(id));
        
    }

    [Fact]
    public async Task GetByIdAsync_ShouldThrowWhenCancellationRequested()
    {
        var id = Guid.NewGuid();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => _service.GetByIdAsync(id, cts.Token));

        _taskRepository.Verify(
            x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never());
        
    }
    
    #endregion

    #region GetResponseBodyAsync

    [Fact]
    public async Task GetResponseBodyAsync_ShouldReturnOpenStreamWhenBodyExists()
    {
        var attempt = new WebhookDeliveryAttempt { Id = Guid.NewGuid(), ResponseBodyStorageKey = "saved.body" };
        using var stream = new MemoryStream([1, 2, 3]);
        using var cts = new CancellationTokenSource();

        _deliveryAttemptRepository.Setup(x => x.GetByIdAsync(attempt.Id, cts.Token)).ReturnsAsync(attempt);
        _responseBodyStorage.Setup(x => x.OpenReadAsync(attempt.ResponseBodyStorageKey, cts.Token)).ReturnsAsync(stream);

        var result = await _service.GetResponseBodyAsync(attempt.Id, cts.Token);

        Assert.Same(stream, result);
        Assert.True(result.CanRead);
        Assert.Equal(0, result.Position);
    }

    [Fact]
    public async Task GetResponseBodyAsync_ShouldNotOpenStorageWhenAttemptIsMissing()
    {
        var id = Guid.NewGuid();
        _deliveryAttemptRepository.Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync((WebhookDeliveryAttempt?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetResponseBodyAsync(id));

        _responseBodyStorage.Verify(x => x.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task GetResponseBodyAsync_ShouldNotOpenStorageWhenKeyIsMissing()
    {
        var attempt = new WebhookDeliveryAttempt { Id = Guid.NewGuid(), ResponseBodyStorageKey = null };
        _deliveryAttemptRepository.Setup(x => x.GetByIdAsync(attempt.Id, CancellationToken.None)).ReturnsAsync(attempt);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetResponseBodyAsync(attempt.Id));

        _responseBodyStorage.Verify(x => x.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task GetResponseBodyAsync_ShouldThrowNotFoundWhenFileIsMissing()
    {
        var attempt = new WebhookDeliveryAttempt { Id = Guid.NewGuid(), ResponseBodyStorageKey = "saved.body" };
        _deliveryAttemptRepository.Setup(x => x.GetByIdAsync(attempt.Id, CancellationToken.None)).ReturnsAsync(attempt);
        _responseBodyStorage.Setup(x => x.OpenReadAsync(attempt.ResponseBodyStorageKey, CancellationToken.None))
            .ReturnsAsync((Stream?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetResponseBodyAsync(attempt.Id));
    }

    [Fact]
    public async Task GetResponseBodyAsync_ShouldPropagateStorageFailure()
    {
        var attempt = new WebhookDeliveryAttempt { Id = Guid.NewGuid(), ResponseBodyStorageKey = "saved.body" };
        var expected = new IOException("Storage unavailable");
        _deliveryAttemptRepository.Setup(x => x.GetByIdAsync(attempt.Id, CancellationToken.None)).ReturnsAsync(attempt);
        _responseBodyStorage.Setup(x => x.OpenReadAsync(attempt.ResponseBodyStorageKey, CancellationToken.None))
            .ThrowsAsync(expected);

        var exception = await Assert.ThrowsAsync<IOException>(() => _service.GetResponseBodyAsync(attempt.Id));

        Assert.Same(expected, exception);
    }

    #endregion

    #region GetReadyToProcessAsync

    [Fact]
    public async Task GetReadyToProcessAsync_ShouldPassBatchSizeAndUtcTimeToRepository()
    {
        IReadOnlyList<WebhookTask> tasks = [CreateTask()];
        IReadOnlyList<WebhookTaskResponse> expected = [new() { Id = tasks[0].Id }];
        using var cts = new CancellationTokenSource();
        var before = DateTime.UtcNow.AddTicks(-TimeSpan.TicksPerMicrosecond);

        _taskRepository.Setup(x => x.GetReadyToProcessAsync(5, It.IsAny<DateTime>(), cts.Token)).ReturnsAsync(tasks);
        _mapper.Setup(x => x.Map<IReadOnlyList<WebhookTaskResponse>>(tasks)).Returns(expected);

        var result = await _service.GetReadyToProcessAsync(5, cts.Token);

        Assert.Same(expected, result);
        _taskRepository.Verify(x => x.GetReadyToProcessAsync(5,
            It.Is<DateTime>(time => time.Kind == DateTimeKind.Utc && time >= before && time <= DateTime.UtcNow),
            cts.Token), Times.Once());
        _taskRepository.Verify(x => x.TryClaimAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()), Times.Never());
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    #endregion

    #region Attempt history

    [Theory]
    [InlineData(HistoryQuery.ByDate)]
    [InlineData(HistoryQuery.ByTask)]
    [InlineData(HistoryQuery.ByTaskAndDate)]
    public async Task GetAttemptsAsync_ShouldReturnMappedPageAndTotalCount(HistoryQuery query)
    {
        var task = CreateTask();
        var date = new DateOnly(2030, 1, 1);
        var pagination = new PaginationRequest { Page = 2, PageSize = 5 };
        IReadOnlyList<WebhookDeliveryAttempt> attempts = [new() { Id = Guid.NewGuid(), WebhookTaskId = task.Id }];
        IReadOnlyList<WebhookTaskDeliveryResponse> expected = [new() { AttemptId = attempts[0].Id }];
        using var cts = new CancellationTokenSource();

        SetupHistory(query, task, date, skip: 5, take: 5, attempts, totalCount: 13, cts.Token);
        _mapper.Setup(x => x.Map<IReadOnlyList<WebhookTaskDeliveryResponse>>(attempts)).Returns(expected);

        var result = await GetHistoryAsync(query, task.Id, date, pagination, cts.Token);

        Assert.Same(expected, result.Items);
        Assert.Equal(2, result.Page);
        Assert.Equal(5, result.PageSize);
        Assert.Equal(13, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        if (query == HistoryQuery.ByDate)
            _taskRepository.Verify(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(HistoryQuery.ByDate)]
    [InlineData(HistoryQuery.ByTask)]
    [InlineData(HistoryQuery.ByTaskAndDate)]
    public async Task GetAttemptsAsync_ShouldPreserveTotalCountForEmptyPage(HistoryQuery query)
    {
        var task = CreateTask();
        var date = new DateOnly(2030, 1, 1);
        var pagination = new PaginationRequest { Page = 4, PageSize = 5 };
        IReadOnlyList<WebhookDeliveryAttempt> attempts = [];
        SetupHistory(query, task, date, 15, 5, attempts, 13);
        _mapper.Setup(x => x.Map<IReadOnlyList<WebhookTaskDeliveryResponse>>(attempts))
            .Returns(Array.Empty<WebhookTaskDeliveryResponse>());

        var result = await GetHistoryAsync(query, task.Id, date, pagination);

        Assert.Empty(result.Items);
        Assert.Equal(13, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        Assert.Equal(4, result.Page);
    }

    [Theory]
    [InlineData(HistoryQuery.ByTask)]
    [InlineData(HistoryQuery.ByTaskAndDate)]
    public async Task GetAttemptsAsync_ShouldNotReadHistoryWhenTaskIsMissing(HistoryQuery query)
    {
        var id = Guid.NewGuid();
        _taskRepository.Setup(x => x.GetByIdAsync(id, CancellationToken.None)).ReturnsAsync((WebhookTask?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            GetHistoryAsync(query, id, new DateOnly(2030, 1, 1), new PaginationRequest()));

        VerifyNoHistoryReads();
    }

    [Theory]
    [InlineData(HistoryQuery.ByDate)]
    [InlineData(HistoryQuery.ByTask)]
    [InlineData(HistoryQuery.ByTaskAndDate)]
    public async Task GetAttemptsAsync_ShouldRejectNullPagination(HistoryQuery query)
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            GetHistoryAsync(query, Guid.NewGuid(), new DateOnly(2030, 1, 1), null!));

        VerifyNoHistoryReads();
        _taskRepository.Verify(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(HistoryQuery.ByDate)]
    [InlineData(HistoryQuery.ByTask)]
    [InlineData(HistoryQuery.ByTaskAndDate)]
    public async Task GetAttemptsAsync_ShouldStopWhenPaginationValidationFails(HistoryQuery query)
    {
        var expected = new ValidationException([new ValidationFailure("Page", "Invalid page")]);
        _paginationValidator.Setup(x => x.ValidateAsync(It.IsAny<IValidationContext>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(expected);

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            GetHistoryAsync(query, Guid.NewGuid(), new DateOnly(2030, 1, 1), new PaginationRequest { Page = 0 }));

        Assert.Same(expected, exception);
        VerifyNoHistoryReads();
        _taskRepository.Verify(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(HistoryQuery.ByDate)]
    [InlineData(HistoryQuery.ByTaskAndDate)]
    public async Task GetAttemptsAsync_ShouldRejectDateWithoutRepresentableNextDay(HistoryQuery query)
    {
        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            GetHistoryAsync(query, Guid.NewGuid(), DateOnly.MaxValue, new PaginationRequest()));

        Assert.Equal("date", Assert.Single(exception.Errors).PropertyName);
        VerifyNoHistoryReads();
    }

    #endregion

    #region AddAsync

    [Fact]
    public async Task AddAsync_ShouldRejectBlockedDestinationBeforeMappingOrSaving()
    {
        _destinationSettings.BlockedOrigins = ["https://receiver.example.com"];

        var exception = await Assert.ThrowsAsync<ValidationException>(() => _service.AddAsync(CreateRequest()));

        var error = Assert.Single(exception.Errors);
        Assert.Equal(nameof(WebhookTaskAddRequest.TargetUrl), error.PropertyName);
        Assert.Equal("Destination is blocked by configuration.", error.ErrorMessage);
        Assert.Empty(_mapper.Invocations);
        Assert.Empty(_taskRepository.Invocations);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task AddAsync_ShouldSavePendingTaskWithNormalizedDefaults()
    {
        var request = CreateRequest();
        request.IdempotencyKey = null;
        request.ContentType = "Application/JSON";
        request.MaxAttempts = 0;
        request.ScheduleTime = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(17);
        var task = SetupRequestMapping(request);
        var expected = new WebhookTaskResponse { Id = task.Id };
        _mapper.Setup(x => x.Map<WebhookTaskResponse>(task)).Returns(expected);
        var before = DateTime.UtcNow.AddTicks(-TimeSpan.TicksPerMicrosecond);

        var result = await _service.AddAsync(request);

        Assert.Same(expected, result);
        Assert.Equal(HookStatus.Pending, task.Status);
        Assert.Equal(0, task.AttemptCount);
        Assert.Equal(3, task.MaxAttempts);
        Assert.Equal(_settings.Timeout, task.DeliveryTimeout);
        Assert.Equal("application/json; charset=utf-8", task.ContentType);
        Assert.Equal(request.ScheduleTime.Value.AddTicks(-7), task.ScheduleTime);
        Assert.InRange(task.CreatedAt, before, DateTime.UtcNow);
        Assert.Equal(DateTimeKind.Utc, task.CreatedAt.Kind);
        Assert.Equal(task.CreatedAt, task.UpdatedAt);
        Assert.Equal(0, task.CreatedAt.Ticks % TimeSpan.TicksPerMicrosecond);
        _taskRepository.Verify(x => x.AddAsync(task, CancellationToken.None), Times.Once());
        _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Once());
        _taskRepository.Verify(x => x.GetByIdempotencyKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task AddAsync_ShouldNotMapOrSaveInvalidRequest()
    {
        var request = CreateRequest();
        var expected = new ValidationException([new ValidationFailure("Payload", "Required")]);
        _validator.Setup(x => x.ValidateAsync(It.IsAny<IValidationContext>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(expected);

        var exception = await Assert.ThrowsAsync<ValidationException>(() => _service.AddAsync(request));

        Assert.Same(expected, exception);
        Assert.Empty(_mapper.Invocations);
        Assert.Empty(_taskRepository.Invocations);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1000)]
    [InlineData(90000)]
    [InlineData(300000)]
    public async Task AddAsync_ShouldPersistRequestedOrConfiguredTimeout(int? timeoutMilliseconds)
    {
        _settings.Timeout = TimeSpan.FromSeconds(7);
        var request = CreateRequest();
        request.IdempotencyKey = null;
        request.DeliveryTimeout = timeoutMilliseconds.HasValue
            ? TimeSpan.FromMilliseconds(timeoutMilliseconds.Value) : null;
        var task = SetupRequestMapping(request);

        await _service.AddAsync(request);

        Assert.Equal(request.DeliveryTimeout ?? TimeSpan.FromSeconds(7), task.DeliveryTimeout);
        _taskRepository.Verify(x => x.AddAsync(task, CancellationToken.None), Times.Once());
        _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Once());
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public async Task AddAsync_ShouldRespectStoredTimeoutOnIdempotentRequests(
        bool uniqueKeyRace, bool explicitTimeout, bool changedTimeout)
    {
        _settings.Timeout = TimeSpan.FromSeconds(7);
        var request = CreateRequest();
        var existing = CreateExistingTask(request);
        existing.DeliveryTimeout = TimeSpan.FromSeconds(90);
        request.DeliveryTimeout = explicitTimeout
            ? TimeSpan.FromSeconds(changedTimeout ? 120 : 90) : null;
        SetupRequestMapping(request);
        var expected = new WebhookTaskResponse { Id = existing.Id, DeliveryTimeout = existing.DeliveryTimeout };
        _mapper.Setup(x => x.Map<WebhookTaskResponse>(existing)).Returns(expected);

        if (uniqueKeyRace)
        {
            _taskRepository.SetupSequence(x => x.GetByIdempotencyKeyAsync(request.IdempotencyKey!, CancellationToken.None))
                .ReturnsAsync((WebhookTask?)null).ReturnsAsync(existing);
            _unitOfWork.Setup(x => x.SaveChangesAsync(CancellationToken.None))
                .ThrowsAsync(new DuplicateIdempotencyKeyException(request.IdempotencyKey!, new Exception("Unique constraint")));
        }
        else
        {
            _taskRepository.Setup(x => x.GetByIdempotencyKeyAsync(request.IdempotencyKey!, CancellationToken.None))
                .ReturnsAsync(existing);
        }

        if (changedTimeout)
        {
            await Assert.ThrowsAsync<IdempotencyConflictException>(() => _service.AddAsync(request));
        }
        else
        {
            var result = await _service.AddAsync(request);

            Assert.Same(expected, result);
            Assert.Equal(TimeSpan.FromSeconds(90), result.DeliveryTimeout);
        }

        _taskRepository.Verify(x => x.AddAsync(It.IsAny<WebhookTask>(), It.IsAny<CancellationToken>()),
            uniqueKeyRace ? Times.Once() : Times.Never());
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            uniqueKeyRace ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task AddAsync_ShouldRejectNullRequest()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.AddAsync(null!));

        Assert.Empty(_validator.Invocations);
        Assert.Empty(_taskRepository.Invocations);
    }

    [Fact]
    public async Task AddAsync_ShouldReturnExistingTaskForEquivalentNormalizedRequest()
    {
        var request = CreateRequest();
        var existing = CreateExistingTask(request);
        existing.Headers = "{\"X-Second\":\"2\",\"X-First\":\"1\"}";
        request.Headers = new Dictionary<string, string> { ["x-first"] = "1", ["x-second"] = "2" };
        request.ContentType = "Application/JSON";
        request.MaxAttempts = 0;
        request.ScheduleTime = existing.ScheduleTime!.Value.AddTicks(7);
        SetupRequestMapping(request);
        var expected = new WebhookTaskResponse { Id = existing.Id };
        _taskRepository.Setup(x => x.GetByIdempotencyKeyAsync(request.IdempotencyKey!, CancellationToken.None)).ReturnsAsync(existing);
        _mapper.Setup(x => x.Map<WebhookTaskResponse>(existing)).Returns(expected);

        var result = await _service.AddAsync(request);

        Assert.Same(expected, result);
        _taskRepository.Verify(x => x.AddAsync(It.IsAny<WebhookTask>(), It.IsAny<CancellationToken>()), Times.Never());
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(nameof(WebhookTaskAddRequest.EventType))]
    [InlineData(nameof(WebhookTaskAddRequest.TargetUrl))]
    [InlineData(nameof(WebhookTaskAddRequest.Payload))]
    [InlineData(nameof(WebhookTaskAddRequest.Headers))]
    [InlineData(nameof(WebhookTaskAddRequest.ContentType))]
    [InlineData(nameof(WebhookTaskAddRequest.HttpMethod))]
    [InlineData(nameof(WebhookTaskAddRequest.MaxAttempts))]
    [InlineData(nameof(WebhookTaskAddRequest.ScheduleTime))]
    [InlineData(nameof(WebhookTaskAddRequest.DeliveryTimeout))]
    public async Task AddAsync_ShouldRejectReusedKeyWithDifferentParameters(string field)
    {
        var request = CreateRequest();
        var existing = CreateExistingTask(request);
        ChangeCreationField(request, field);
        SetupRequestMapping(request);
        _taskRepository.Setup(x => x.GetByIdempotencyKeyAsync(request.IdempotencyKey!, CancellationToken.None)).ReturnsAsync(existing);

        var exception = await Assert.ThrowsAsync<IdempotencyConflictException>(() => _service.AddAsync(request));

        Assert.Equal(request.IdempotencyKey, exception.IdempotencyKey);
        _taskRepository.Verify(x => x.AddAsync(It.IsAny<WebhookTask>(), It.IsAny<CancellationToken>()), Times.Never());
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task AddAsync_ShouldRereadExistingTaskAfterUniqueKeyRace()
    {
        var request = CreateRequest();
        var existing = CreateExistingTask(request);
        SetupRequestMapping(request);
        var expected = new WebhookTaskResponse { Id = existing.Id };
        var duplicate = new DuplicateIdempotencyKeyException(request.IdempotencyKey!, new Exception("Unique constraint"));
        _taskRepository.SetupSequence(x => x.GetByIdempotencyKeyAsync(request.IdempotencyKey!, CancellationToken.None))
            .ReturnsAsync((WebhookTask?)null).ReturnsAsync(existing);
        _unitOfWork.Setup(x => x.SaveChangesAsync(CancellationToken.None)).ThrowsAsync(duplicate);
        _mapper.Setup(x => x.Map<WebhookTaskResponse>(existing)).Returns(expected);

        var result = await _service.AddAsync(request);

        Assert.Same(expected, result);
        _taskRepository.Verify(x => x.GetByIdempotencyKeyAsync(request.IdempotencyKey!, CancellationToken.None), Times.Exactly(2));
        _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Once());
    }

    [Fact]
    public async Task AddAsync_ShouldRejectDifferentParametersFoundAfterUniqueKeyRace()
    {
        var request = CreateRequest();
        var existing = CreateExistingTask(request);
        existing.Payload = "{\"different\":true}";
        SetupRequestMapping(request);
        _taskRepository.SetupSequence(x => x.GetByIdempotencyKeyAsync(request.IdempotencyKey!, CancellationToken.None))
            .ReturnsAsync((WebhookTask?)null).ReturnsAsync(existing);
        _unitOfWork.Setup(x => x.SaveChangesAsync(CancellationToken.None))
            .ThrowsAsync(new DuplicateIdempotencyKeyException(request.IdempotencyKey!, new Exception("Unique constraint")));

        var exception = await Assert.ThrowsAsync<IdempotencyConflictException>(() => _service.AddAsync(request));

        Assert.Equal(request.IdempotencyKey, exception.IdempotencyKey);
        _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Once());
    }

    [Fact]
    public async Task AddAsync_ShouldPropagateDuplicateWhenRereadFindsNothing()
    {
        var request = CreateRequest();
        SetupRequestMapping(request);
        var expected = new DuplicateIdempotencyKeyException(request.IdempotencyKey!, new Exception("Unique constraint"));
        _taskRepository.Setup(x => x.GetByIdempotencyKeyAsync(request.IdempotencyKey!, CancellationToken.None))
            .ReturnsAsync((WebhookTask?)null);
        _unitOfWork.Setup(x => x.SaveChangesAsync(CancellationToken.None)).ThrowsAsync(expected);

        var exception = await Assert.ThrowsAsync<DuplicateIdempotencyKeyException>(() => _service.AddAsync(request));

        Assert.Same(expected, exception);
    }

    [Fact]
    public async Task AddAsync_ShouldNotHandleDuplicateForAnotherKey()
    {
        var request = CreateRequest();
        SetupRequestMapping(request);
        var expected = new DuplicateIdempotencyKeyException("another-key", new Exception("Unique constraint"));
        _unitOfWork.Setup(x => x.SaveChangesAsync(CancellationToken.None)).ThrowsAsync(expected);

        var exception = await Assert.ThrowsAsync<DuplicateIdempotencyKeyException>(() => _service.AddAsync(request));

        Assert.Same(expected, exception);
        _taskRepository.Verify(x => x.GetByIdempotencyKeyAsync(request.IdempotencyKey!, CancellationToken.None), Times.Once());
    }

    #endregion

    #region SendWebhookAsync

    [Fact]
    public async Task SendWebhookAsync_ShouldRejectBlockedDestinationWithoutCreatingHttpClient()
    {
        _destinationSettings.BlockedOrigins = ["https://receiver.example.com"];

        var result = await _service.SendWebhookAsync(CreateTask(), Guid.NewGuid());

        Assert.Equal(WebhookDeliveryErrorKind.BlockedDestination, result.ErrorKind);
        Assert.Equal("Destination is blocked by configuration.", result.ErrorMessage);
        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.Null(result.StoredBody);
        Assert.Equal(0, result.ElapsedMilliseconds);
        Assert.Empty(_httpClientFactory.Invocations);
        Assert.Empty(_responseBodyStorage.Invocations);
    }

    [Fact]
    public async Task SendWebhookAsync_ShouldSendUtf8RequestAndStoreRawResponse()
    {
        var task = CreateTask();
        task.HttpMethod = "PATCH";
        task.Payload = "{\"message\":\"Привет\"}";
        task.Headers = "{\"X-Request-Id\":\"request-123\"}";
        var attemptId = Guid.NewGuid();
        byte[] responseBytes = [0, 255, 128, 65];
        var stored = new StoredBodyResponse { StorageKey = attemptId + ".body", SizeBytes = responseBytes.Length };
        Stream? savedStream = null;
        SetupHttp(async (request, ct) =>
        {
            Assert.Equal(HttpMethod.Patch, request.Method);
            Assert.Equal(task.TargetUrl, request.RequestUri!.AbsoluteUri);
            Assert.Equal(task.Payload, await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal("application/json", request.Content.Headers.ContentType!.MediaType);
            Assert.Equal("utf-8", request.Content.Headers.ContentType.CharSet);
            Assert.Equal("request-123", Assert.Single(request.Headers.GetValues("X-Request-Id")));
            var response = new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new ByteArrayContent(responseBytes) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream") { CharSet = "unknown-charset" };
            return response;
        });
        _responseBodyStorage.Setup(x => x.SaveAsync(attemptId, It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid _, Stream body, CancellationToken ct) =>
            {
                savedStream = body;
                using var copy = new MemoryStream();
                await body.CopyToAsync(copy, ct);
                Assert.Equal(responseBytes, copy.ToArray());
                return stored;
            });

        var result = await _service.SendWebhookAsync(task, attemptId);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpStatusCode.Accepted, result.StatusCode);
        Assert.Equal(WebhookDeliveryErrorKind.None, result.ErrorKind);
        Assert.Null(result.ErrorMessage);
        Assert.Null(result.ResponseBodyError);
        Assert.Same(stored, result.StoredBody);
        Assert.True(result.ElapsedMilliseconds >= 0);
        Assert.NotNull(savedStream);
        Assert.False(savedStream.CanRead);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(204, true)]
    [InlineData(400, false)]
    [InlineData(503, false)]
    public async Task SendWebhookAsync_ShouldReturnHttpStatusAndSaveEvenEmptyBody(int statusCode, bool expectedSuccess)
    {
        SetupHttpResponse(statusCode, []);
        var stored = SetupStoredBody(0);

        var result = await _service.SendWebhookAsync(CreateTask(), Guid.NewGuid());

        Assert.Equal((HttpStatusCode)statusCode, result.StatusCode);
        Assert.Equal(expectedSuccess, result.IsSuccess);
        Assert.Same(stored, result.StoredBody);
    }

    [Theory]
    [InlineData(WebhookDeliveryErrorKind.Network)]
    [InlineData(WebhookDeliveryErrorKind.Timeout)]
    public async Task SendWebhookAsync_ShouldClassifyTransportFailures(WebhookDeliveryErrorKind errorKind)
    {
        SetupTransportFailure(errorKind);

        var result = await _service.SendWebhookAsync(CreateTask(), Guid.NewGuid());

        Assert.Equal(errorKind, result.ErrorKind);
        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.Null(result.StoredBody);
        Assert.NotEmpty(result.ErrorMessage!);
        _responseBodyStorage.Verify(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task SendWebhookAsync_ShouldPreserveStatusProvidedByHttpRequestException()
    {
        SetupHttp((_, _) => throw new HttpRequestException("Gateway error", null, HttpStatusCode.BadGateway));

        var result = await _service.SendWebhookAsync(CreateTask(), Guid.NewGuid());

        Assert.Equal(HttpStatusCode.BadGateway, result.StatusCode);
        Assert.Equal(WebhookDeliveryErrorKind.Network, result.ErrorKind);
        Assert.False(result.IsSuccess);
    }

    [Theory]
    [InlineData("io")]
    [InlineData("http")]
    [InlineData("access")]
    [InlineData("limit")]
    public async Task SendWebhookAsync_ShouldPreserveHttpOutcomeWhenStorageFails(string failure)
    {
        SetupHttpResponse(200);
        Exception expected = failure switch
        {
            "io" => new IOException("Disk unavailable"),
            "http" => new HttpRequestException("Body connection lost", null, HttpStatusCode.BadGateway),
            "access" => new UnauthorizedAccessException("Storage access denied"),
            "limit" => new ResponseBodyTooLargeException(16),
            _ => throw new ArgumentOutOfRangeException(nameof(failure))
        };
        _responseBodyStorage.Setup(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(expected);

        var result = await _service.SendWebhookAsync(CreateTask(), Guid.NewGuid());

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal(WebhookDeliveryErrorKind.None, result.ErrorKind);
        Assert.Null(result.ErrorMessage);
        Assert.Null(result.StoredBody);
        Assert.Equal(expected.Message, result.ResponseBodyError);
    }

    [Fact]
    public async Task SendWebhookAsync_ShouldPreserveHttpOutcomeWhenResponseStreamCannotBeOpened()
    {
        SetupHttp((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new FailingHttpContent(new IOException("Response stream unavailable"))
        }));

        var result = await _service.SendWebhookAsync(CreateTask(), Guid.NewGuid());

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal(WebhookDeliveryErrorKind.None, result.ErrorKind);
        Assert.Null(result.ErrorMessage);
        Assert.Null(result.StoredBody);
        Assert.NotEmpty(result.ResponseBodyError!);
        _responseBodyStorage.Verify(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task SendWebhookAsync_ShouldPropagateUnexpectedStorageFailure()
    {
        SetupHttpResponse(200);
        var expected = new InvalidOperationException("Invalid storage configuration");
        _responseBodyStorage.Setup(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(expected);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.SendWebhookAsync(CreateTask(), Guid.NewGuid()));

        Assert.Same(expected, exception);
    }

    [Fact]
    public async Task SendWebhookAsync_ShouldCancelWaitingForHeadersAtTaskDeadline()
    {
        var task = CreateTask();
        task.DeliveryTimeout = TimeSpan.FromMilliseconds(200);
        SetupHttp(async (_, ct) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var result = await _service.SendWebhookAsync(task, Guid.NewGuid()).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(result.IsSuccess);
        Assert.Equal(WebhookDeliveryErrorKind.Timeout, result.ErrorKind);
        Assert.Null(result.StatusCode);
        Assert.Null(result.StoredBody);
        Assert.Null(result.ResponseBodyError);
        Assert.NotEmpty(result.ErrorMessage!);
        _responseBodyStorage.Verify(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task SendWebhookAsync_ShouldRejectNullTask()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.SendWebhookAsync(null!, Guid.NewGuid()));

        Assert.Empty(_httpClientFactory.Invocations);
    }

    #endregion

    #region ProcessTasksAsync

    [Fact]
    public async Task ProcessTasksAsync_ShouldFailBlockedTaskWithoutRetryAndContinueBatch()
    {
        var blocked = CreateTask();
        blocked.TargetUrl = "http://api:8080/api/webhooktasks";
        var allowed = CreateTask();
        var workerId = Guid.NewGuid();
        _destinationSettings.BlockedOrigins = ["http://api:8080"];
        SetupClaimedTask(blocked, workerId);
        SetupClaimedTask(allowed, workerId);
        SetupBatch([blocked, allowed]);
        SetupStoredBody();
        SetupHttpResponse(200);

        var count = await _service.ProcessTasksAsync(5, workerId, TimeSpan.FromSeconds(7));

        Assert.Equal(2, count);
        Assert.Equal(HookStatus.Failed, blocked.Status);
        Assert.Equal(1, blocked.AttemptCount);
        Assert.Null(blocked.WorkerId);
        Assert.Null(blocked.NextAttemptAt);
        Assert.NotNull(blocked.FailureAt);
        Assert.Null(blocked.LastStatusCode);
        Assert.Equal("Destination is blocked by configuration.", blocked.LastError);
        var attempt = Assert.Single(_createdAttempts, x => x.WebhookTaskId == blocked.Id);
        Assert.False(attempt.IsSuccess);
        Assert.NotNull(attempt.FinishedAt);
        Assert.Null(attempt.StatusCode);
        Assert.Null(attempt.ResponseBodyStorageKey);
        Assert.Equal(blocked.LastError, attempt.ErrorMessage);
        Assert.Equal(HookStatus.Succeeded, allowed.Status);
        _httpClientFactory.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Once());
        _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Exactly(4));
    }

    [Fact]
    public async Task ProcessTasksAsync_ShouldReturnZeroWithoutStartingTransactionForEmptyBatch()
    {
        SetupBatch([]);

        var count = await _service.ProcessTasksAsync(5, Guid.NewGuid(), TimeSpan.FromSeconds(7));

        Assert.Equal(0, count);
        Assert.Empty(_transactions);
        Assert.Empty(_httpClientFactory.Invocations);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task ProcessTasksAsync_ShouldSkipTaskWhenClaimIsLost()
    {
        var task = CreateTask();
        SetupBatch([task]);

        var count = await _service.ProcessTasksAsync(5, Guid.NewGuid(), TimeSpan.FromSeconds(7));

        Assert.Equal(0, count);
        Assert.Empty(_createdAttempts);
        Assert.Empty(_httpClientFactory.Invocations);
        var transaction = Assert.Single(_transactions);
        transaction.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Never());
        transaction.Verify(x => x.DisposeAsync(), Times.Once());
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(200, 0, 3, HookStatus.Succeeded)]
    [InlineData(201, 0, 3, HookStatus.Succeeded)]
    [InlineData(204, 0, 3, HookStatus.Succeeded)]
    [InlineData(299, 0, 3, HookStatus.Succeeded)]
    [InlineData(302, 0, 3, HookStatus.Failed)]
    [InlineData(400, 0, 3, HookStatus.Failed)]
    [InlineData(401, 0, 3, HookStatus.Failed)]
    [InlineData(404, 0, 3, HookStatus.Failed)]
    [InlineData(408, 0, 3, HookStatus.Retrying)]
    [InlineData(429, 0, 3, HookStatus.Retrying)]
    [InlineData(500, 0, 3, HookStatus.Retrying)]
    [InlineData(503, 0, 3, HookStatus.Retrying)]
    [InlineData(599, 0, 3, HookStatus.Retrying)]
    [InlineData(600, 0, 3, HookStatus.Failed)]
    [InlineData(503, 2, 3, HookStatus.Failed)]
    [InlineData(429, 0, 1, HookStatus.Failed)]
    public async Task ProcessTasksAsync_ShouldApplyHttpOutcomeAndAttemptBudget(int statusCode, int previousAttempts,
        int maxAttempts, HookStatus expectedStatus)
    {
        var task = CreateTask();
        task.AttemptCount = previousAttempts;
        task.MaxAttempts = maxAttempts;
        var workerId = Guid.NewGuid();
        var retryDelay = TimeSpan.FromSeconds(7);
        SetupClaimedTask(task, workerId);
        var stored = SetupStoredBody(3);
        SetupHttp((_, _) =>
        {
            var transaction = Assert.Single(_transactions);
            transaction.Verify(x => x.CommitAsync(CancellationToken.None), Times.Once());
            transaction.Verify(x => x.DisposeAsync(), Times.Once());
            _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Once());
            Assert.Equal(HookStatus.InProgress, task.Status);
            Assert.Equal(workerId, task.WorkerId);
            Assert.Equal(previousAttempts + 1, task.AttemptCount);
            Assert.Null(Assert.Single(_createdAttempts).FinishedAt);
            return Task.FromResult(new HttpResponseMessage((HttpStatusCode)statusCode) { Content = new ByteArrayContent([1, 2, 3]) });
        });

        var count = await _service.ProcessTasksAsync(5, workerId, retryDelay);

        var attempt = Assert.Single(_createdAttempts);
        Assert.Equal(1, count);
        Assert.Equal(expectedStatus, task.Status);
        Assert.Equal(previousAttempts + 1, attempt.AttemptNumber);
        Assert.Equal(task.Id, attempt.WebhookTaskId);
        Assert.Equal(statusCode, attempt.StatusCode);
        Assert.Equal(expectedStatus == HookStatus.Succeeded, attempt.IsSuccess);
        Assert.Equal(task.UpdatedAt, attempt.FinishedAt);
        Assert.True(attempt.FinishedAt >= attempt.StartedAt);
        Assert.True(attempt.DurationMs >= 0);
        Assert.Equal(stored.StorageKey, attempt.ResponseBodyStorageKey);
        Assert.Equal(stored.SizeBytes, attempt.ResponseBodySizeBytes);
        Assert.Equal(attempt.StatusCode, task.LastStatusCode);
        Assert.Equal(attempt.ResponseBodyStorageKey, task.LastResponseBodyStorageKey);
        Assert.Equal(attempt.ResponseBodySizeBytes, task.LastResponseBodySizeBytes);
        Assert.Equal(attempt.ErrorMessage, task.LastError);
        Assert.Null(task.WorkerId);
        if (expectedStatus == HookStatus.Succeeded)
            Assert.Null(attempt.ErrorMessage);
        else
            Assert.Equal($"Receiver returned HTTP {statusCode}.", attempt.ErrorMessage);
        AssertTaskTiming(task, expectedStatus, retryDelay);
        _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Exactly(2));
        _responseBodyStorage.Verify(x => x.SaveAsync(attempt.Id, It.IsAny<Stream>(),
            It.Is<CancellationToken>(token => token.CanBeCanceled)), Times.Once());
    }

    [Theory]
    [InlineData(WebhookDeliveryErrorKind.Network, 3, HookStatus.Retrying)]
    [InlineData(WebhookDeliveryErrorKind.Timeout, 3, HookStatus.Retrying)]
    [InlineData(WebhookDeliveryErrorKind.Network, 1, HookStatus.Failed)]
    [InlineData(WebhookDeliveryErrorKind.Timeout, 1, HookStatus.Failed)]
    public async Task ProcessTasksAsync_ShouldApplyTransportFailureAndAttemptBudget(WebhookDeliveryErrorKind errorKind,
        int maxAttempts, HookStatus expectedStatus)
    {
        var task = CreateTask();
        task.MaxAttempts = maxAttempts;
        var workerId = Guid.NewGuid();
        var delay = TimeSpan.FromSeconds(7);
        SetupClaimedTask(task, workerId);
        SetupTransportFailure(errorKind);

        var count = await _service.ProcessTasksAsync(5, workerId, delay);

        var attempt = Assert.Single(_createdAttempts);
        Assert.Equal(1, count);
        Assert.Equal(expectedStatus, task.Status);
        Assert.Equal(1, task.AttemptCount);
        Assert.False(attempt.IsSuccess);
        Assert.NotEmpty(attempt.ErrorMessage!);
        Assert.Null(attempt.StatusCode);
        Assert.Null(attempt.ResponseBodyStorageKey);
        Assert.Null(attempt.ResponseBodySizeBytes);
        Assert.Null(task.WorkerId);
        AssertTaskTiming(task, expectedStatus, delay);
    }

    [Fact]
    public async Task ProcessTasksAsync_ShouldUseAttemptCountReloadedAfterClaim()
    {
        var task = CreateTask();
        var workerId = Guid.NewGuid();
        SetupClaimedTask(task, workerId);
        _taskRepository.Setup(x => x.ReloadAsync(task, CancellationToken.None))
            .Callback(() =>
            {
                task.AttemptCount = 2;
                task.WorkerId = workerId;
            }).Returns(Task.CompletedTask);
        SetupHttpResponse(503);
        SetupStoredBody();

        await _service.ProcessTasksAsync(5, workerId, TimeSpan.FromSeconds(7));

        Assert.Equal(3, task.AttemptCount);
        Assert.Equal(3, Assert.Single(_createdAttempts).AttemptNumber);
        Assert.Equal(HookStatus.Failed, task.Status);
    }

    [Fact]
    public async Task ProcessTasksAsync_ShouldCountOnlyClaimedTasksInMixedBatch()
    {
        var skipped = CreateTask();
        var claimed = CreateTask();
        var workerId = Guid.NewGuid();
        SetupClaimedTask(claimed, workerId);
        SetupBatch([skipped, claimed]);
        SetupHttpResponse(400);
        SetupStoredBody();

        var count = await _service.ProcessTasksAsync(5, workerId, TimeSpan.FromSeconds(7));

        Assert.Equal(1, count);
        Assert.Equal(claimed.Id, Assert.Single(_createdAttempts).WebhookTaskId);
        Assert.Equal(0, skipped.AttemptCount);
        Assert.Equal(HookStatus.Failed, claimed.Status);
    }

    [Fact]
    public async Task ProcessTasksAsync_ShouldNotSendWhenPreparationCannotBeSaved()
    {
        var task = CreateTask();
        var workerId = Guid.NewGuid();
        var expected = new InvalidOperationException("Save failed");
        SetupClaimedTask(task, workerId);
        _unitOfWork.Setup(x => x.SaveChangesAsync(CancellationToken.None)).ThrowsAsync(expected);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.ProcessTasksAsync(5, workerId, TimeSpan.FromSeconds(7)));

        Assert.Same(expected, exception);
        Assert.Empty(_httpClientFactory.Invocations);
        var transaction = Assert.Single(_transactions);
        transaction.Verify(x => x.CommitAsync(It.IsAny<CancellationToken>()), Times.Never());
        transaction.Verify(x => x.DisposeAsync(), Times.Once());
    }

    [Fact]
    public async Task ProcessTasksAsync_ShouldPropagateFailureToSaveDeliveryResult()
    {
        var task = CreateTask();
        var workerId = Guid.NewGuid();
        var expected = new InvalidOperationException("Result save failed");
        SetupClaimedTask(task, workerId);
        SetupHttpResponse(200);
        SetupStoredBody();
        _unitOfWork.SetupSequence(x => x.SaveChangesAsync(CancellationToken.None)).ReturnsAsync(1).ThrowsAsync(expected);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.ProcessTasksAsync(5, workerId, TimeSpan.FromSeconds(7)));

        Assert.Same(expected, exception);
        _httpClientFactory.Verify(x => x.CreateClient(It.IsAny<string>()), Times.Once());
        Assert.Single(_transactions).Verify(x => x.CommitAsync(CancellationToken.None), Times.Once());
    }

    [Theory]
    [InlineData(200, 3, HookStatus.Succeeded, false)]
    [InlineData(400, 3, HookStatus.Failed, false)]
    [InlineData(503, 3, HookStatus.Retrying, false)]
    [InlineData(503, 1, HookStatus.Failed, false)]
    [InlineData(200, 3, HookStatus.Succeeded, true)]
    [InlineData(400, 3, HookStatus.Failed, true)]
    [InlineData(503, 3, HookStatus.Retrying, true)]
    public async Task ProcessTasksAsync_ShouldFinishAttemptUsingHttpStatusWhenStorageFails(
        int statusCode, int maxAttempts, HookStatus expectedStatus, bool limitExceeded)
    {
        var task = CreateTask();
        task.MaxAttempts = maxAttempts;
        var workerId = Guid.NewGuid();
        var delay = TimeSpan.FromSeconds(7);
        SetupClaimedTask(task, workerId);
        SetupHttpResponse(statusCode);
        var error = limitExceeded
            ? new ResponseBodyTooLargeException(16) : new IOException("Disk unavailable");
        _responseBodyStorage.Setup(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(error);

        var count = await _service.ProcessTasksAsync(5, workerId, delay);

        var attempt = Assert.Single(_createdAttempts);
        Assert.Equal(1, count);
        Assert.Equal(expectedStatus, task.Status);
        Assert.Equal(statusCode, attempt.StatusCode);
        Assert.Equal(statusCode, task.LastStatusCode);
        Assert.Equal(statusCode == 200, attempt.IsSuccess);
        Assert.NotNull(attempt.FinishedAt);
        Assert.Equal(error.Message, attempt.ResponseBodyError);
        Assert.Null(attempt.ResponseBodyStorageKey);
        Assert.Null(attempt.ResponseBodySizeBytes);
        Assert.Equal(statusCode == 200 ? null : $"Receiver returned HTTP {statusCode}.", attempt.ErrorMessage);
        Assert.Equal(attempt.ErrorMessage, task.LastError);
        Assert.Null(task.WorkerId);
        AssertTaskTiming(task, expectedStatus, delay);
        _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Exactly(2));
    }

    [Theory]
    [InlineData(200, HookStatus.Succeeded)]
    [InlineData(503, HookStatus.Retrying)]
    public async Task ProcessTasksAsync_ShouldPreserveHttpOutcomeWhenBodyCaptureExceedsDeadline(
        int statusCode, HookStatus expectedStatus)
    {
        var task = CreateTask();
        task.DeliveryTimeout = TimeSpan.FromMilliseconds(200);
        var workerId = Guid.NewGuid();
        var delay = TimeSpan.FromSeconds(7);
        SetupClaimedTask(task, workerId);
        SetupHttpResponse(statusCode);
        var bodyStarted = false;
        _responseBodyStorage.Setup(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid _, Stream _, CancellationToken token) =>
            {
                bodyStarted = true;
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return new StoredBodyResponse { StorageKey = "unused.body", SizeBytes = 0 };
            });

        var count = await _service.ProcessTasksAsync(5, workerId, delay).WaitAsync(TimeSpan.FromSeconds(5));

        var attempt = Assert.Single(_createdAttempts);
        Assert.True(bodyStarted);
        Assert.Equal(1, count);
        Assert.Equal(expectedStatus, task.Status);
        Assert.Equal(statusCode, attempt.StatusCode);
        Assert.Equal(statusCode == 200, attempt.IsSuccess);
        Assert.Equal("Response body capture exceeded the delivery timeout.", attempt.ResponseBodyError);
        Assert.Null(attempt.ResponseBodyStorageKey);
        Assert.Null(attempt.ResponseBodySizeBytes);
        Assert.Null(task.WorkerId);
        AssertTaskTiming(task, expectedStatus, delay);
        _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Exactly(2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProcessTasksAsync_ShouldPropagateCallerCancellationDuringBodyCapture(bool ioFailure)
    {
        var task = CreateTask();
        var workerId = Guid.NewGuid();
        using var cts = new CancellationTokenSource();
        SetupClaimedTask(task, workerId);
        SetupHttpResponse(200);
        _responseBodyStorage.Setup(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Returns((Guid _, Stream _, CancellationToken token) =>
            {
                cts.Cancel();
                return ioFailure
                    ? Task.FromException<StoredBodyResponse>(new IOException("Connection closed during shutdown"))
                    : Task.FromCanceled<StoredBodyResponse>(token);
            });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.ProcessTasksAsync(5, workerId, TimeSpan.FromSeconds(7), cts.Token));

        Assert.Equal(HookStatus.InProgress, task.Status);
        Assert.Equal(workerId, task.WorkerId);
        Assert.Null(Assert.Single(_createdAttempts).FinishedAt);
        _unitOfWork.Verify(x => x.SaveChangesAsync(cts.Token), Times.Once());
    }

    [Theory]
    [InlineData(1998, 2000)]
    [InlineData(1999, 1999)]
    public async Task ProcessTasksAsync_ShouldTruncateBodyErrorWithoutSplittingSurrogatePair(
        int prefixLength, int expectedLength)
    {
        var task = CreateTask();
        var workerId = Guid.NewGuid();
        SetupClaimedTask(task, workerId);
        SetupHttpResponse(200);
        var error = new string('a', prefixLength) + "😀suffix";
        _responseBodyStorage.Setup(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException(error));

        await _service.ProcessTasksAsync(5, workerId, TimeSpan.FromSeconds(7));

        var attempt = Assert.Single(_createdAttempts);
        Assert.Equal(HookStatus.Succeeded, task.Status);
        Assert.Equal(error[..expectedLength], attempt.ResponseBodyError);
        Assert.False(char.IsHighSurrogate(attempt.ResponseBodyError![^1]));
        Assert.Null(attempt.ErrorMessage);
        Assert.Null(task.LastError);
    }

    [Fact]
    public async Task ProcessTasksAsync_ShouldPreserveInterruptedAttemptWhenCallerCancelsDuringSend()
    {
        var task = CreateTask();
        var workerId = Guid.NewGuid();
        using var cts = new CancellationTokenSource();
        SetupClaimedTask(task, workerId);
        SetupHttp((_, ct) =>
        {
            cts.Cancel();
            return Task.FromCanceled<HttpResponseMessage>(ct);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.ProcessTasksAsync(5, workerId, TimeSpan.FromSeconds(7), cts.Token));

        Assert.Equal(HookStatus.InProgress, task.Status);
        Assert.Equal(workerId, task.WorkerId);
        Assert.Null(Assert.Single(_createdAttempts).FinishedAt);
        _unitOfWork.Verify(x => x.SaveChangesAsync(cts.Token), Times.Once());
        _responseBodyStorage.Verify(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(1998, 2000)]
    [InlineData(1999, 1999)]
    public async Task ProcessTasksAsync_ShouldTruncateErrorWithoutSplittingSurrogatePair(int prefixLength, int expectedLength)
    {
        var task = CreateTask();
        var workerId = Guid.NewGuid();
        SetupClaimedTask(task, workerId);
        var error = new string('a', prefixLength) + "😀suffix";
        SetupHttp((_, _) => throw new HttpRequestException(error));

        await _service.ProcessTasksAsync(5, workerId, TimeSpan.FromSeconds(7));

        var message = Assert.Single(_createdAttempts).ErrorMessage!;
        Assert.Equal(expectedLength, message.Length);
        Assert.False(char.IsHighSurrogate(message[^1]));
        Assert.Equal(error[..expectedLength], message);
        Assert.Equal(message, task.LastError);
    }

    #endregion

    #region RecoverInterruptedTasksAsync

    [Fact]
    public async Task RecoverInterruptedTasksAsync_ShouldNotSaveWhenThereAreNoInterruptedAttempts()
    {
        _deliveryAttemptRepository.Setup(x => x.GetUnfinishedForInProgressTasksAsync(CancellationToken.None))
            .ReturnsAsync(new List<WebhookDeliveryAttempt>());

        await _service.RecoverInterruptedTasksAsync(TimeSpan.FromSeconds(7));

        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(1, 3, HookStatus.Retrying)]
    [InlineData(3, 3, HookStatus.Failed)]
    [InlineData(4, 3, HookStatus.Failed)]
    public async Task RecoverInterruptedTasksAsync_ShouldCloseAttemptAndRespectRemainingBudget(int attemptCount,
        int maxAttempts, HookStatus expectedStatus)
    {
        var task = CreateTask();
        task.Status = HookStatus.InProgress;
        task.WorkerId = Guid.NewGuid();
        task.AttemptCount = attemptCount;
        task.MaxAttempts = maxAttempts;
        task.LastStatusCode = 200;
        task.LastResponseBodyStorageKey = "old.body";
        task.LastResponseBodySizeBytes = 10;
        task.SuccessAt = task.FailureAt = DateTime.UtcNow.AddHours(-1);
        var started = DateTime.UtcNow.AddMinutes(-1);
        var attempt = new WebhookDeliveryAttempt
        {
            WebhookTaskId = task.Id, WebhookTask = task, AttemptNumber = attemptCount,
            StartedAt = started, StatusCode = 200, DurationMs = 10, IsSuccess = true,
            ResponseBodyStorageKey = "old.body", ResponseBodySizeBytes = 10, ResponseBodyError = "Old capture error"
        };
        var delay = TimeSpan.FromSeconds(7);
        _deliveryAttemptRepository.Setup(x => x.GetUnfinishedForInProgressTasksAsync(CancellationToken.None))
            .ReturnsAsync([attempt]);

        await _service.RecoverInterruptedTasksAsync(delay);

        Assert.Equal(expectedStatus, task.Status);
        Assert.Equal(attemptCount, task.AttemptCount);
        Assert.Equal(started, attempt.StartedAt);
        Assert.Equal(task.UpdatedAt, attempt.FinishedAt);
        Assert.False(attempt.IsSuccess);
        Assert.Null(attempt.StatusCode);
        Assert.Null(attempt.DurationMs);
        Assert.Null(attempt.ResponseBodyStorageKey);
        Assert.Null(attempt.ResponseBodySizeBytes);
        Assert.Null(attempt.ResponseBodyError);
        Assert.Equal("Delivery interrupted; outcome unknown.", attempt.ErrorMessage);
        Assert.Equal(attempt.ErrorMessage, task.LastError);
        Assert.Null(task.WorkerId);
        Assert.Null(task.LastStatusCode);
        Assert.Null(task.LastResponseBodyStorageKey);
        Assert.Null(task.LastResponseBodySizeBytes);
        AssertTaskTiming(task, expectedStatus, delay);
        _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Once());
        Assert.Empty(_httpClientFactory.Invocations);
        Assert.Empty(_createdAttempts);
    }

    [Fact]
    public async Task RecoverInterruptedTasksAsync_ShouldSaveWholeBatchOnce()
    {
        var tasks = new[] { CreateTask(), CreateTask() };
        foreach (var task in tasks)
        {
            task.Status = HookStatus.InProgress;
            task.WorkerId = Guid.NewGuid();
            task.AttemptCount = 1;
        }
        var attempts = tasks.Select(task => new WebhookDeliveryAttempt
        {
            WebhookTaskId = task.Id,
            WebhookTask = task,
            AttemptNumber = task.AttemptCount,
            StartedAt = DateTime.UtcNow.AddMinutes(-1)
        }).ToList();
        _deliveryAttemptRepository.Setup(x => x.GetUnfinishedForInProgressTasksAsync(CancellationToken.None)).ReturnsAsync(attempts);

        await _service.RecoverInterruptedTasksAsync(TimeSpan.FromSeconds(7));

        Assert.All(attempts, attempt => Assert.Equal(HookStatus.Retrying, attempt.WebhookTask.Status));
        Assert.Equal(attempts[0].FinishedAt, attempts[1].FinishedAt);
        _unitOfWork.Verify(x => x.SaveChangesAsync(CancellationToken.None), Times.Once());
    }

    #endregion

    #region Cancellation and retry delay

    [Theory]
    [InlineData(nameof(WebhookTaskService.GetByIdAsync))]
    [InlineData(nameof(WebhookTaskService.GetResponseBodyAsync))]
    [InlineData(nameof(WebhookTaskService.GetReadyToProcessAsync))]
    [InlineData(nameof(WebhookTaskService.GetAttemptsByDateAsync))]
    [InlineData(nameof(WebhookTaskService.GetAttemptsByTaskIdAsync))]
    [InlineData(nameof(WebhookTaskService.GetAttemptsByTaskIdAndDateAsync))]
    [InlineData(nameof(WebhookTaskService.AddAsync))]
    [InlineData(nameof(WebhookTaskService.SendWebhookAsync))]
    [InlineData(nameof(WebhookTaskService.ProcessTasksAsync))]
    [InlineData(nameof(WebhookTaskService.RecoverInterruptedTasksAsync))]
    public async Task PublicMethods_ShouldObserveCancellationBeforeAccessingDependencies(string method)
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var id = Guid.NewGuid();
        var date = new DateOnly(2030, 1, 1);
        var pagination = new PaginationRequest();
        var delay = TimeSpan.FromSeconds(7);
        Func<Task> action = method switch
        {
            nameof(WebhookTaskService.GetByIdAsync) => () => _service.GetByIdAsync(id, cts.Token),
            nameof(WebhookTaskService.GetResponseBodyAsync) => () => _service.GetResponseBodyAsync(id, cts.Token),
            nameof(WebhookTaskService.GetReadyToProcessAsync) => () => _service.GetReadyToProcessAsync(5, cts.Token),
            nameof(WebhookTaskService.GetAttemptsByDateAsync) => () => _service.GetAttemptsByDateAsync(date, pagination, cts.Token),
            nameof(WebhookTaskService.GetAttemptsByTaskIdAsync) => () => _service.GetAttemptsByTaskIdAsync(id, pagination, cts.Token),
            nameof(WebhookTaskService.GetAttemptsByTaskIdAndDateAsync) => () => _service.GetAttemptsByTaskIdAndDateAsync(id, date, pagination, cts.Token),
            nameof(WebhookTaskService.AddAsync) => () => _service.AddAsync(CreateRequest(), cts.Token),
            nameof(WebhookTaskService.SendWebhookAsync) => () => _service.SendWebhookAsync(CreateTask(), id, cts.Token),
            nameof(WebhookTaskService.ProcessTasksAsync) => () => _service.ProcessTasksAsync(5, id, delay, cts.Token),
            nameof(WebhookTaskService.RecoverInterruptedTasksAsync) => () => _service.RecoverInterruptedTasksAsync(delay, cts.Token),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };

        var exception = await Assert.ThrowsAsync<OperationCanceledException>(action);

        Assert.Equal(cts.Token, exception.CancellationToken);
        Assert.Empty(_taskRepository.Invocations);
        Assert.Empty(_deliveryAttemptRepository.Invocations);
        Assert.Empty(_unitOfWork.Invocations);
        Assert.Empty(_httpClientFactory.Invocations);
        Assert.Empty(_responseBodyStorage.Invocations);
        Assert.Empty(_mapper.Invocations);
        Assert.Empty(_validator.Invocations);
        Assert.Empty(_paginationValidator.Invocations);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(-1, true)]
    public async Task ProcessingAndRecovery_ShouldRejectNonPositiveRetryDelay(int seconds, bool recovery)
    {
        var delay = TimeSpan.FromSeconds(seconds);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => recovery
            ? _service.RecoverInterruptedTasksAsync(delay)
            : _service.ProcessTasksAsync(5, Guid.NewGuid(), delay));

        Assert.Empty(_taskRepository.Invocations);
        Assert.Empty(_deliveryAttemptRepository.Invocations);
    }

    #endregion

    #region Helpers

    public enum HistoryQuery
    {
        ByDate,
        ByTask,
        ByTaskAndDate
    }

    private static WebhookTaskAddRequest CreateRequest() => new()
    {
        EventType = "order.created", TargetUrl = "https://receiver.example.com/webhook", Payload = "{}",
        ContentType = "application/json", HttpMethod = "POST", MaxAttempts = 3,
        IdempotencyKey = "order-created-123", ScheduleTime = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc)
    };

    private static WebhookTask CreateTask() => new()
    {
        Id = Guid.NewGuid(), EventType = "order.created", TargetUrl = "https://receiver.example.com/webhook",
        Payload = "{}", ContentType = "application/json; charset=utf-8", HttpMethod = "POST",
        Status = HookStatus.Pending, MaxAttempts = 3, DeliveryTimeout = TimeSpan.FromSeconds(30)
    };

    private WebhookTask SetupRequestMapping(WebhookTaskAddRequest request)
    {
        var task = new WebhookTask
        {
            Id = Guid.NewGuid(), EventType = request.EventType, TargetUrl = request.TargetUrl, Payload = request.Payload,
            ContentType = request.ContentType, HttpMethod = request.HttpMethod, MaxAttempts = request.MaxAttempts,
            IdempotencyKey = request.IdempotencyKey, ScheduleTime = request.ScheduleTime,
            Headers = request.Headers is null ? null : JsonSerializer.Serialize(request.Headers)
        };
        _mapper.Setup(x => x.Map<WebhookTask>(request)).Returns(task);
        _taskRepository.Setup(x => x.AddAsync(task, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        return task;
    }

    private static WebhookTask CreateExistingTask(WebhookTaskAddRequest request) => new()
    {
        Id = Guid.NewGuid(), EventType = request.EventType, TargetUrl = request.TargetUrl, Payload = request.Payload,
        ContentType = "application/json; charset=utf-8", HttpMethod = request.HttpMethod, MaxAttempts = request.MaxAttempts,
        DeliveryTimeout = request.DeliveryTimeout ?? TimeSpan.FromSeconds(30),
        IdempotencyKey = request.IdempotencyKey, ScheduleTime = request.ScheduleTime,
        Headers = request.Headers is null ? null : JsonSerializer.Serialize(request.Headers)
    };

    private static void ChangeCreationField(WebhookTaskAddRequest request, string field)
    {
        switch (field)
        {
            case nameof(WebhookTaskAddRequest.EventType): request.EventType = "order.updated"; break;
            case nameof(WebhookTaskAddRequest.TargetUrl): request.TargetUrl = "https://other.example.com/webhook"; break;
            case nameof(WebhookTaskAddRequest.Payload): request.Payload = "{\"changed\":true}"; break;
            case nameof(WebhookTaskAddRequest.Headers): request.Headers = new() { ["X-Changed"] = "true" }; break;
            case nameof(WebhookTaskAddRequest.ContentType): request.ContentType = "text/plain"; break;
            case nameof(WebhookTaskAddRequest.HttpMethod): request.HttpMethod = "PUT"; break;
            case nameof(WebhookTaskAddRequest.MaxAttempts): request.MaxAttempts = 4; break;
            case nameof(WebhookTaskAddRequest.ScheduleTime): request.ScheduleTime = request.ScheduleTime!.Value.AddDays(1); break;
            case nameof(WebhookTaskAddRequest.DeliveryTimeout): request.DeliveryTimeout = TimeSpan.FromSeconds(90); break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    private Task<PagedResponse<WebhookTaskDeliveryResponse>> GetHistoryAsync(HistoryQuery query, Guid taskId,
        DateOnly date, PaginationRequest pagination, CancellationToken ct = default) => query switch
    {
        HistoryQuery.ByDate => _service.GetAttemptsByDateAsync(date, pagination, ct),
        HistoryQuery.ByTask => _service.GetAttemptsByTaskIdAsync(taskId, pagination, ct),
        HistoryQuery.ByTaskAndDate => _service.GetAttemptsByTaskIdAndDateAsync(taskId, date, pagination, ct),
        _ => throw new ArgumentOutOfRangeException(nameof(query))
    };

    private void SetupHistory(HistoryQuery query, WebhookTask task, DateOnly date, int skip, int take,
        IReadOnlyList<WebhookDeliveryAttempt> attempts, int totalCount, CancellationToken ct = default)
    {
        _taskRepository.Setup(x => x.GetByIdAsync(task.Id, ct)).ReturnsAsync(task);
        switch (query)
        {
            case HistoryQuery.ByDate:
                _deliveryAttemptRepository.Setup(x => x.GetAttemptsByDateAsync(date, skip, take, ct)).ReturnsAsync((attempts, totalCount));
                break;
            case HistoryQuery.ByTask:
                _deliveryAttemptRepository.Setup(x => x.GetByWebhookTaskIdAsync(task.Id, skip, take, ct)).ReturnsAsync((attempts, totalCount));
                break;
            case HistoryQuery.ByTaskAndDate:
                _deliveryAttemptRepository.Setup(x => x.GetAttemptsByTaskIdAndDateAsync(task.Id, date, skip, take, ct)).ReturnsAsync((attempts, totalCount));
                break;
        }
    }

    private void VerifyNoHistoryReads()
    {
        _deliveryAttemptRepository.Verify(x => x.GetAttemptsByDateAsync(It.IsAny<DateOnly>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<CancellationToken>()), Times.Never());
        _deliveryAttemptRepository.Verify(x => x.GetByWebhookTaskIdAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<CancellationToken>()), Times.Never());
        _deliveryAttemptRepository.Verify(x => x.GetAttemptsByTaskIdAndDateAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(),
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    private void SetupBatch(IReadOnlyList<WebhookTask> tasks)
    {
        _taskRepository.Setup(x => x.GetReadyToProcessAsync(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(tasks);
    }

    private void SetupClaimedTask(WebhookTask task, Guid workerId)
    {
        SetupBatch([task]);
        _taskRepository.Setup(x => x.TryClaimAsync(task.Id, workerId, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        _taskRepository.Setup(x => x.ReloadAsync(task, It.IsAny<CancellationToken>()))
            .Callback(() => task.WorkerId = workerId).Returns(Task.CompletedTask);
    }

    private StoredBodyResponse SetupStoredBody(long size = 3)
    {
        var stored = new StoredBodyResponse { StorageKey = Guid.NewGuid() + ".body", SizeBytes = size };
        _responseBodyStorage.Setup(x => x.SaveAsync(It.IsAny<Guid>(), It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(stored);
        return stored;
    }

    private void SetupHttpResponse(int statusCode, byte[]? body = null)
    {
        SetupHttp((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)statusCode)
        {
            Content = new ByteArrayContent(body ?? [1, 2, 3])
        }));
    }

    private void SetupTransportFailure(WebhookDeliveryErrorKind kind)
    {
        SetupHttp((_, _) => kind == WebhookDeliveryErrorKind.Timeout
            ? Task.FromException<HttpResponseMessage>(new TaskCanceledException("Request timed out"))
            : Task.FromException<HttpResponseMessage>(new HttpRequestException("Connection failed")));
    }

    private void SetupHttp(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
    {
        _httpClientFactory.Setup(x => x.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(new TestHttpMessageHandler(send)) { Timeout = Timeout.InfiniteTimeSpan });
    }

    private static void AssertTaskTiming(WebhookTask task, HookStatus expectedStatus, TimeSpan delay)
    {
        Assert.Equal(expectedStatus == HookStatus.Succeeded ? task.UpdatedAt : (DateTime?)null, task.SuccessAt);
        Assert.Equal(expectedStatus == HookStatus.Failed ? task.UpdatedAt : (DateTime?)null, task.FailureAt);
        Assert.Equal(expectedStatus == HookStatus.Retrying ? task.UpdatedAt.Add(delay) : (DateTime?)null, task.NextAttemptAt);
    }

    private sealed class TestHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request, ct);
    }

    private sealed class FailingHttpContent(Exception exception) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => Task.FromException(exception);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    #endregion
}
