# HTTP API

[Documentation](../README.md)

All webhook endpoints require the installation's API key in `X-Api-Key`.
Missing or invalid keys return `401`. The public `/health` endpoint is a
liveness check.

Examples use the default Compose address, `http://127.0.0.1:5072`, and run from
the repository root.

## Endpoints

| Method | Route | Description |
| --- | --- | --- |
| POST | `/api/WebhookTasks` | Create a delivery task. |
| GET | `/api/WebhookTasks/{id}` | Get a task and its current state. |
| GET | `/api/WebhookTasks/attempts/{webhookId}` | Get a task's attempt history. |
| GET | `/api/WebhookTasks/attempts?date=2026-12-11` | Get attempts started on a given day. |
| GET | `/api/WebhookTasks/{webhookId}/attempts?date=2026-12-11` | Get a task's attempts for a given day. |
| GET | `/api/WebhookTasks/attempts/{attemptId}/body` | Download a saved response body. |

## Create a task

```sh
curl -X POST http://127.0.0.1:5072/api/WebhookTasks \
  -H "X-Api-Key: $(cat .secrets/api_key)" \
  -H "Content-Type: application/json" \
  -d '{
    "eventType": "order.created",
    "targetUrl": "https://receiver.example.com/webhooks/orders",
    "payload": "{\"orderId\":123}",
    "idempotencyKey": "order-created-123",
    "maxAttempts": 3
  }'
```

Replace `targetUrl` with your receiver's URL. The API returns `201 Created` with
the task and its URL in the `Location` header. Delivery runs in the background.

`payload` is a string containing the outgoing request body. `eventType` uses
dot-separated lowercase names, such as `order.created` or `payment.transfer.failed`.
The HTTP method defaults to POST; the content type defaults to JSON with UTF-8.

Optional fields:

| Field | Behavior |
| --- | --- |
| `httpMethod` | Outgoing HTTP method. |
| `contentType` | Payload media type; the charset is UTF-8. |
| `headers` | Object containing receiver request headers. Transport headers are managed by Hookd. |
| `maxAttempts` | Total attempt limit, including the first delivery; omitted or `0` uses `3`. |
| `scheduleTime` | UTC timestamp for the earliest first attempt. |
| `deliveryTimeout` | Per-attempt deadline, for example `"00:01:30"`; omitted uses the configured default. |
| `idempotencyKey` | Optional key to deduplicate task creation. |

Timeouts must be positive whole milliseconds and cannot exceed the configured
maximum. Destinations in `BlockedOrigins` are rejected with `400`.

### Idempotency

Reusing a key with the same normalized request returns the existing task with
`201 Created`. Different parameters return `409 Conflict`. Replays that omit
`deliveryTimeout` retain the original task's timeout even if the global default
has changed.

A key prevents duplicate task creation, not duplicate delivery at the receiver.
Generate the key in your backend and reuse it when retrying the same creation request.

## Get a task

```http
GET /api/WebhookTasks/{id}
```

The response includes the task's status, attempt count, next retry time and last
HTTP result. Status values are currently numeric:

| Value | Status |
| --- | --- |
| `0` | Pending |
| `1` | InProgress |
| `2` | Retrying |
| `3` | Succeeded |
| `4` | Failed |

## Attempt history

All three history endpoints accept `page` and `pageSize`:

```http
GET /api/WebhookTasks/attempts?date=2026-12-11&page=1&pageSize=20
```

Pages start at `1`. The default page size is `20`, the maximum is `100`.
Date filters use the attempt's `startedAt` in UTC.

```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalCount": 0,
  "totalPages": 0
}
```

Each item includes the attempt ID and number, HTTP status, delivery error,
response storage metadata, start and finish times, and `durationMs` in milliseconds.
A missing HTTP status means no response status was recorded. `responseBodyError`
describes a capture failure separately from the delivery outcome.

## Response bodies

```http
GET /api/WebhookTasks/attempts/{attemptId}/body
```

The endpoint streams the original bytes as `application/octet-stream`, with
`{attemptId}.body` as the download name. The receiver's HTTP status is available
in attempt history. An empty response produces a zero-byte file.

Capture is bounded by the delivery timeout and maximum body size. A failed
capture leaves no partial download and is reported in `responseBodyError`.
A known successful HTTP response remains successful even if its body could not
be saved; retry decisions follow the delivery result, not the storage error.

See [storage configuration](../configuration/README.md#response-storage) for limits
and the storage directory.

## Errors

| Status | Meaning |
| --- | --- |
| `400` | Invalid request, pagination, date or blocked destination. |
| `401` | Missing or invalid API key. |
| `404` | Task, attempt or saved response body not found. |
| `409` | An idempotency key was reused with different request parameters. |
| `500` | Unexpected server error. |

Application errors use `ProblemDetails`; validation responses include field
errors. Authentication failures return `401` without that validation response.
