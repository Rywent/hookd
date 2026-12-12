# Configuration

[Documentation](../README.md)

Application defaults are in [appsettings.json](../../Hookd.API/appsettings.json).
Docker mounts [appsettings.Production.json](../../docker/appsettings.Production.json)
over those defaults. Settings are read at startup; restart the application to
apply changes. For Compose, recreate the API container as described in
[deployment](../deployment/README.md#deployment-settings).

## Workers

| Setting | Default | Meaning |
| --- | --- | --- |
| `WebhookDelivery:WorkerCount` | `1` | Concurrent delivery loops in one process. |
| `WebhookDelivery:BatchSize` | `5` | Candidates read per worker batch. |
| `WebhookDelivery:IdleDelay` | `00:00:05` | Wait before polling again after an empty batch. |
| `WebhookDelivery:RetryDelay` | `00:00:30` | Delay for retries and interrupted deliveries recovered at startup. |

All values must be positive. Each worker sends one request at a time; a larger
batch does not increase HTTP concurrency. Changing `RetryDelay` does not move
retry timestamps already saved in the database.

## Delivery timeout

| Setting | Default | Meaning |
| --- | --- | --- |
| `WebhookTaskTimeOut:Timeout` | `00:00:30` | Per-attempt timeout assigned when a task omits it. |
| `WebhookTaskTimeOut:MaxTimeout` | `00:05:00` | Maximum timeout accepted when creating a task. |

Both values must be positive whole milliseconds, and `Timeout` must not exceed
`MaxTimeout`. A request can set its own `deliveryTimeout` within that range.
The deadline covers sending, waiting for headers, reading the response and
saving its body.

The chosen timeout is stored with the task. Changing the default does not alter
existing tasks. If headers have already arrived, a body capture timeout does not
replace the known HTTP result. See [response bodies](../api/README.md#response-bodies).

## Response storage

| Setting | Default | Meaning |
| --- | --- | --- |
| `ResponseBodyStorage:RootPath` | `data/responses` | Directory for saved response bodies. |
| `ResponseBodyStorage:MaxResponseBodyBytes` | `67108864` | Maximum complete body size in bytes: 64 MiB. |

Docker uses `/app/data/responses` on a persistent volume. Outside Docker, a
relative `RootPath` is resolved from the process working directory.

The byte limit must be positive. It is enforced while streaming, including when
the receiver does not provide `Content-Length`. An oversized body is discarded;
no truncated download is kept. The attempt records the capture failure in
`responseBodyError` while retaining the HTTP result.

This limit applies to each response, not total disk usage. Automatic retention
and deletion of stored bodies are not implemented yet.

## Blocked destinations

`WebhookDestinations:BlockedOrigins` contains HTTP or HTTPS origins: scheme,
host and port. A trailing `/` is allowed; credentials, other paths, query strings
and fragments are rejected during startup validation.

```json
{
  "WebhookDestinations": {
    "BlockedOrigins": [
      "http://api:8080",
      "https://hooks.example.com"
    ]
  }
}
```

This is an example, not a replacement for the deployment's full list. Add your
public origin to the existing entries. `http://api:8080` blocks every path on that
origin, including `/health` and `/api/WebhookTasks`. It does not block
`http://api:9000` or `https://api:8080`.

Matching ignores host case and a trailing DNS dot, supports IDN hostnames and
uses the scheme's default port when one is omitted. Different DNS names or IP
aliases for the same server are not automatically matched. This is a denylist
of known origins, not complete SSRF protection. Private-network receivers are allowed.

Creation of a blocked task returns `400`. Saved tasks are checked again before
each send; a blocked destination produces a failed attempt without an HTTP
request or retry. Other tasks in the batch continue normally.

The base list is empty. Development and Docker configurations supply addresses
for their respective Hookd ports. Add other addresses used by your installation.
Configuration arrays merge by index across providers; edit the JSON file when
replacing the list rather than assuming an environment override clears it.

## Authentication and connection

`ApiKey:Key` and `ConnectionStrings:DefaultConnection` come from secret storage.
Use .NET User Secrets for Development and the generated files for Compose.
Files mounted under `/run/secrets` override other providers for the same keys.

The API key must be nonblank and at least 32 characters long. Use a randomly
generated value. The same key grants access to all webhook endpoints in the
installation; there are no separate user accounts or tenant permissions.

## HTTPS and logging

`HttpsRedirection:Enabled` defaults to `true`. Docker sets it to `false` for the
private HTTP listener behind an SSH tunnel or HTTPS reverse proxy.

Logging uses the `Serilog` section. The Docker configuration writes to the console
and `/app/logs/log-.txt`, with daily rotation, a 10 MiB size limit and seven
retained files.
