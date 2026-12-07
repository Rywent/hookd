using Hookd.Application.DTOs.Requests;
using Hookd.Application.DTOs.Requests.Webhook;
using Hookd.Application.DTOs.Responses;
using Hookd.Application.DTOs.Responses.Webhook;
using Hookd.Application.Interfaces.Webhook;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Hookd.API.Controllers;
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class WebhookTasksController(IWebhookTaskService webhookTaskService) : ControllerBase
{
    // GET api/WebhookTasks/id
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<WebhookTaskResponse>> GetById(Guid id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var webhookTask = await webhookTaskService.GetByIdAsync(id, ct);
        return Ok(webhookTask);
    }
    
    // GET /api/WebhookTasks/attempts/{attemptId}/body
    [HttpGet("attempts/{attemptId:guid}/body")]
    public async Task<IActionResult> GetAttemptBody(Guid attemptId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        
        var response = await webhookTaskService.GetResponseBodyAsync(attemptId, ct);

        return File(response, "application/octet-stream", $"{attemptId}.body");
    }
    
    
    
    // GET api/WebhookTasks/attempts/webhookId
    [HttpGet("attempts/{webhookId:guid}")]
    public async Task<ActionResult<PagedResponse<WebhookTaskDeliveryResponse>>> GetAttemptsByTaskId(Guid webhookId,
        [FromQuery] PaginationRequest pagination, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var response = await webhookTaskService.GetAttemptsByTaskIdAsync(webhookId, pagination, ct);

        return Ok(response);
    }


    // GET api/WebhookTasks/attempts?date=2026-12-01
    [HttpGet("attempts")]
    public async Task<ActionResult<PagedResponse<WebhookTaskDeliveryResponse>>> GetAttemptsByDate([FromQuery, BindRequired] DateOnly date,
        [FromQuery] PaginationRequest pagination, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var response = await webhookTaskService.GetAttemptsByDateAsync(date, pagination, ct);

        return Ok(response);
    }

    // GET /api/WebhookTasks/{webhookId}/attempts?date=2026-12-01
    [HttpGet("{webhookId:guid}/attempts")]
    public async Task<ActionResult<PagedResponse<WebhookTaskDeliveryResponse>>> GetAttemptsByTaskIdAndDate(Guid webhookId, [FromQuery, BindRequired] DateOnly date,
        [FromQuery] PaginationRequest pagination, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var response = await webhookTaskService.GetAttemptsByTaskIdAndDateAsync(webhookId, date, pagination, ct);

        return Ok(response);
    }
    
    // POST: api/WebhookTasks/
    [HttpPost]
    public async Task<ActionResult<WebhookTaskResponse>> CreateWebhookTask(WebhookTaskAddRequest request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        
        var response = await webhookTaskService.AddAsync(request, ct);
        
        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    

}
