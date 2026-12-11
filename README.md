# Hookd

**Hookd (Hook Dispatcher)** is a self-hosted service for reliable HTTP webhook delivery. It accepts delivery tasks, stores them in a database, and sends them asynchronously through a background worker.

> **Work in progress.** Core delivery, startup recovery and the HTTP API are implemented.

## Overview

Hookd handles outgoing webhook delivery **separately from the main application**.
Instead of sending an HTTP request and managing retries itself, the application
submits a delivery task to Hookd.

Tasks are stored in **PostgreSQL** and processed by a **background worker**.
Each delivery attempt is recorded with its result, response status and duration.
Temporary failures are **retried with a delay** until the attempt limit is reached.
Tasks can also be **scheduled for a later time**.

Response bodies are stored as **raw bytes in files** and can be downloaded by
delivery attempt ID. No text decoding or truncation is applied.

Hookd runs as a **separate Docker container** on **your own infrastructure**.
Your backend submits delivery tasks through **Hookd's HTTP API**.

## How it works

**Task creation**

```mermaid
---
config:
  theme: base
  htmlLabels: false
  fontFamily: "Arial, sans-serif"
  themeVariables:
    darkMode: true
    background: "#0b1426"
    primaryColor: "#112d4e"
    primaryTextColor: "#e6f0ff"
    primaryBorderColor: "#386c9f"
    secondaryColor: "#163d63"
    tertiaryColor: "#0e223b"
    lineColor: "#6f9dcd"
    textColor: "#e6f0ff"
    edgeLabelBackground: "#0b1426"
    clusterBkg: "#0e223b"
    clusterBorder: "#386c9f"
    fontSize: "16px"
  flowchart:
    curve: linear
    nodeSpacing: 28
    rankSpacing: 36
    padding: 14
---
flowchart LR
    Request["POST task"] --> Validate{"Valid?"}
    Validate -->|No| Invalid["400 Bad Request"]
    Validate -->|Yes| Key{"`Idempotency
key exists?`"}
    Key -->|No key or new key| Save[("`Save Pending
PostgreSQL`")]
    Key -->|Yes| Match{"Same request?"}
    Match -->|No| Conflict["409 Conflict"]
    Match -->|Yes| Existing["Existing task"]
    Save --> Created["`201 Created
Task ID`"]
    Existing --> Created

    classDef default fill:#112d4e,stroke:#386c9f,stroke-width:1.5px,color:#e6f0ff;
    classDef decision fill:#163d63,stroke:#649bce,stroke-width:1.5px,color:#e6f0ff;
    classDef result fill:#183957,stroke:#649bce,stroke-width:1.5px,color:#e6f0ff;
    classDef wait fill:#0e223b,stroke:#386c9f,stroke-width:1.5px,stroke-dasharray:4 3,color:#c5d8ed;
    class Validate,Key,Match decision;
    class Created,Invalid,Conflict result;
```

**Task preparation**

```mermaid
---
config:
  theme: base
  htmlLabels: false
  fontFamily: "Arial, sans-serif"
  themeVariables:
    darkMode: true
    background: "#0b1426"
    primaryColor: "#112d4e"
    primaryTextColor: "#e6f0ff"
    primaryBorderColor: "#386c9f"
    secondaryColor: "#163d63"
    tertiaryColor: "#0e223b"
    lineColor: "#6f9dcd"
    textColor: "#e6f0ff"
    edgeLabelBackground: "#0b1426"
    clusterBkg: "#0e223b"
    clusterBorder: "#386c9f"
    fontSize: "16px"
  flowchart:
    curve: linear
    nodeSpacing: 28
    rankSpacing: 36
    padding: 14
---
flowchart LR
    Fetch[("`Read due tasks
Pending / Retrying`")] --> Empty{"Batch empty?"}
    Empty -->|Yes| Idle["Wait IdleDelay"]
    Idle -.-> Fetch
    Empty -->|No| Claim

    subgraph Transaction["Database transaction"]
        Claim{"Claim task?"} -->|Won| Prepare["`InProgress
AttemptCount + 1
Create attempt`"]
        Prepare --> Commit["Save + commit"]
    end

    Claim -->|Lost| Skip["Next candidate"]

    classDef default fill:#112d4e,stroke:#386c9f,stroke-width:1.5px,color:#e6f0ff;
    classDef decision fill:#163d63,stroke:#649bce,stroke-width:1.5px,color:#e6f0ff;
    classDef result fill:#183957,stroke:#649bce,stroke-width:1.5px,color:#e6f0ff;
    classDef wait fill:#0e223b,stroke:#386c9f,stroke-width:1.5px,stroke-dasharray:4 3,color:#c5d8ed;
    class Empty,Claim decision;
    class Idle,Skip wait;
    class Commit result;
```

**Delivery result**

```mermaid
---
config:
  theme: base
  htmlLabels: false
  fontFamily: "Arial, sans-serif"
  themeVariables:
    darkMode: true
    background: "#0b1426"
    primaryColor: "#112d4e"
    primaryTextColor: "#e6f0ff"
    primaryBorderColor: "#386c9f"
    secondaryColor: "#163d63"
    tertiaryColor: "#0e223b"
    lineColor: "#6f9dcd"
    textColor: "#e6f0ff"
    edgeLabelBackground: "#0b1426"
    clusterBkg: "#0e223b"
    clusterBorder: "#386c9f"
    fontSize: "16px"
  flowchart:
    curve: linear
    nodeSpacing: 28
    rankSpacing: 36
    padding: 14
---
flowchart LR
    Send["Send HTTP request"] -->|Response| Body[("`Save raw body
File storage`")]
    Send -->|Network error / timeout| Outcome{"Outcome"}
    Body --> Outcome
    Outcome -->|HTTP 2xx| Success["Succeeded"]
    Outcome -->|Retry allowed| Retry["`Retrying
Set NextAttemptAt`"]
    Outcome -->|No retry| Failed["Failed"]
    Success --> Save[("`Finish attempt
Save task
Release WorkerId`")]
    Retry --> Save
    Failed --> Save

    classDef default fill:#112d4e,stroke:#386c9f,stroke-width:1.5px,color:#e6f0ff;
    classDef decision fill:#163d63,stroke:#649bce,stroke-width:1.5px,color:#e6f0ff;
    classDef result fill:#183957,stroke:#649bce,stroke-width:1.5px,color:#e6f0ff;
    classDef wait fill:#0e223b,stroke:#386c9f,stroke-width:1.5px,stroke-dasharray:4 3,color:#c5d8ed;
    class Outcome decision;
    class Success,Retry,Failed result;
```

The worker processes ready tasks in batches. When no tasks are ready, it waits for the configured idle delay before checking again.

Several workers can run in one process. An atomic database update reserves each
task for one worker before sending. Claiming the task and creating its attempt
are committed in the same transaction.

Retries are scheduled for network errors, timeouts, and HTTP 408, 429 or 5xx
responses while attempts remain. Other unsuccessful responses or an exhausted
attempt limit result in a Failed task. The attempt limit includes the first delivery.

On startup, unfinished InProgress attempts are closed with an unknown outcome.
Tasks with attempts remaining are scheduled for retry; exhausted tasks become Failed.

A receiver may accept a webhook before the connection is lost. A retry can
therefore deliver the same event again. Receivers should handle duplicate events.

## Architecture & design patterns

The project follows **Clean Architecture**.

* **Domain:** Domain entities, repository interfaces and enums.
* **Persistence:** Repository implementations, entity configurations, migrations and `DbContext`.
* **Application:** Business logic, DTOs (requests and responses), services and their interfaces, custom exceptions, mapping (AutoMapper profiles) and validators (FluentValidation).
* **Infrastructure:** File storage for response bodies.
* **API:** Application hosting, HTTP endpoints, dependency injection, configuration and the background worker.

## Tech Stack

* **Framework**: .NET 10 / ASP.NET Core Web API
* **Database**: PostgreSQL
* **ORM**: Entity Framework Core (Code-First)
* **Object Mapping**: AutoMapper
* **Validation**: FluentValidation
* **Logging**: Serilog

## Run with Docker

Requires Docker with Compose and OpenSSL. Run from the repository root:

```sh
sh docker/setup-secrets.sh
docker compose up -d --build --wait
```

The setup script creates random credentials in `.secrets/`. Running it again keeps
the existing values. These files stay outside Git and the image. Keep them with
your backups: replacing a password file does not change the password in an
existing database.

The API listens on **http://127.0.0.1:5072**. PostgreSQL is available only inside
the Compose network. Hookd runs as a non-root user, and the application database
role has no superuser, role creation or database creation privileges.

```sh
curl http://127.0.0.1:5072/health
docker compose logs -f api
```

`/health` is a liveness check. All webhook endpoints require the `X-Api-Key`
header. For example:

```sh
curl -H "X-Api-Key: $(cat .secrets/api_key)" \
  "http://127.0.0.1:5072/api/WebhookTasks/attempts?date=2026-12-11"
```

Compose mounts the key and database connection as read-only secret files.
Hookd reads them from `/run/secrets`; local User Secrets are not used in the
container. The private `.secrets` directory has mode `700`. Individual files have
mode `444` so the non-root container processes can read their assigned mounts.
Secret contents must not have a trailing newline; the setup script handles this.

**Settings**

Edit `docker/appsettings.Production.json` to configure workers, timeouts, response
storage and logging. Apply changes with:

```sh
docker compose up -d --force-recreate --wait api
```

Copy `.env.example` to `.env` if you need a different host port, configuration
file or secrets directory. For a custom secrets directory, pass the same path to
`sh docker/setup-secrets.sh /your/secrets/directory`.
The two `HOOKD_*SUBNET` values select private Docker subnets. Change them in
`.env` if they overlap an existing network on your server.

The default deployment is intended for private access. HTTPS redirection is
disabled inside the container. Use an SSH tunnel to a test server, or terminate
HTTPS at a reverse proxy before exposing the API. Only submit trusted destination
URLs until an outbound destination policy is implemented.

Inside the container, `localhost` refers to Hookd itself. To reach a receiver on
the Docker host, use `host.docker.internal` and the receiver's published port.

**Persistence and updates**

Named volumes keep PostgreSQL data, response files and logs across container
recreation. File logs rotate at 10 MiB and retain seven files. Docker container
logs are also bounded. EF Core migrations run automatically before the API starts.

```sh
docker compose build --pull
docker compose up -d --wait
```

`docker compose down` stops and removes the containers but keeps the volumes.
Adding `--volumes` deletes the database, stored responses and logs. Back up the
database, response storage and matching secret files before updates. Changing
the PostgreSQL major version requires a database upgrade, not just an image tag change.

Run one Hookd application instance per database. `WorkerCount` controls concurrent
delivery loops inside that instance; startup recovery assumes exclusive access.

## HTTP API

Send the installation's API key in the `X-Api-Key` header. Missing or invalid keys
return **401**.

| Method | Route | Description |
| --- | --- | --- |
| POST | `/api/WebhookTasks` | Create a delivery task. |
| GET | `/api/WebhookTasks/{id}` | Get a task and its current delivery state. |
| GET | `/api/WebhookTasks/attempts/{webhookId}` | Get attempt history for a task. |
| GET | `/api/WebhookTasks/attempts?date=2026-12-04` | Get attempts started on a specific day. |
| GET | `/api/WebhookTasks/{webhookId}/attempts?date=2026-12-04` | Get a task's attempts for a specific day. |
| GET | `/api/WebhookTasks/attempts/{attemptId}/body` | Download a saved response body. |

**Create a task**

```json
{
  "eventType": "order.created",
  "targetUrl": "https://receiver.example.com/webhooks/orders",
  "payload": "{\"orderId\":123}",
  "idempotencyKey": "order-created-123",
  "maxAttempts": 3
}
```

The API returns **201 Created** with the task and its URL in the `Location` header.
Delivery runs in the background. `payload` is a string containing the request body.
The default HTTP method is POST and the default content type is JSON with UTF-8.
Use `scheduleTime` with a UTC timestamp to delay the first attempt.
An optional `deliveryTimeout`, such as `"00:01:30"`, sets the deadline for each
attempt, including response reading and storage. Omit it to use the configured
default. Values must be positive, use whole milliseconds and not exceed the
configured maximum.

An optional **idempotency key** prevents duplicate task creation. Reusing the key
with the same normalized request returns the existing task; different parameters
return **409 Conflict**. This does not prevent duplicate delivery at the receiver.

**Attempt history**

All three history endpoints accept `page` and `pageSize`:

```http
GET /api/WebhookTasks/attempts?date=2026-12-04&page=1&pageSize=20
```

Pages start at **1**. The default page size is **20**, the maximum is **100**.
Date filters use the attempt's `StartedAt` in **UTC**.

```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalCount": 0,
  "totalPages": 0
}
```

Task statuses are currently returned as numbers: **0** Pending, **1** InProgress,
**2** Retrying, **3** Succeeded and **4** Failed.

**Response bodies**

The body endpoint streams the saved bytes as `application/octet-stream`, with
`{attemptId}.body` as the download name. The receiver's original HTTP status is
available in attempt history.

Response capture is limited by the configured timeout and maximum body size.
Failed captures leave no partial file and are reported in `responseBodyError` in
attempt history. A known successful HTTP response remains successful even if its
body could not be saved; retry decisions still follow the HTTP delivery result.

Invalid requests return **400**. Missing tasks, attempts or saved bodies return
**404**. Errors use `ProblemDetails`; validation responses include field errors.

## Configuration

Defaults are in `Hookd.API/appsettings.json`. Docker deployments override them
through `docker/appsettings.Production.json`. Settings are read at startup.

| Setting | Default | Description |
| --- | --- | --- |
| `WebhookDelivery:WorkerCount` | `1` | Concurrent workers in one process. |
| `WebhookDelivery:BatchSize` | `5` | Candidates read per worker batch. |
| `WebhookDelivery:IdleDelay` | `00:00:05` | Wait between empty batches. |
| `WebhookDelivery:RetryDelay` | `00:00:30` | Delay for retries and interrupted deliveries recovered at startup. |
| `WebhookTaskTimeOut:Timeout` | `00:00:30` | Per-attempt timeout assigned when a task omits it. |
| `WebhookTaskTimeOut:MaxTimeout` | `00:05:00` | Maximum timeout accepted when creating a task. |
| `ResponseBodyStorage:RootPath` | `data/responses` | Directory for saved response bodies. |
| `ResponseBodyStorage:MaxResponseBodyBytes` | `67108864` | Maximum complete response body size, in bytes (64 MiB). |
| `HttpsRedirection:Enabled` | `true` | HTTPS redirection; disabled in the private Docker deployment. |

`ApiKey:Key` and `ConnectionStrings:DefaultConnection` come from secret storage.
In Development, use .NET User Secrets. In Compose, use the generated secret files;
their values override other configuration sources for the same keys.

Each worker sends one request at a time. Increasing `BatchSize` does not increase
HTTP concurrency. Existing retry timestamps are not changed when `RetryDelay` changes.

`RootPath` is relative to the process working directory unless an absolute path
is provided. Keep this directory persistent when running Hookd in a container.
