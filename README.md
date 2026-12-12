# Hookd

Hookd (Hook Dispatcher) sends outgoing webhooks for your backend. Submit a delivery
task through the API; workers send the request and record the result. It runs on
your own server with PostgreSQL and file storage for response bodies.

## Features

- Scheduled delivery and retries for network errors, timeouts and HTTP 408, 429 or 5xx.
- Concurrent workers with atomic task claiming and recovery after a restart.
- Idempotency keys to prevent duplicate task creation.
- Attempt history with HTTP status, errors and duration.
- Response body downloads without text decoding.
- Per-task timeouts, response size limits and configurable destination blocking.
- API key authentication.

## How it works

```mermaid
---
config:
  theme: base
  themeVariables:
    darkMode: true
    primaryColor: "#112d4e"
    primaryTextColor: "#e6f0ff"
    primaryBorderColor: "#386c9f"
    lineColor: "#6f9dcd"
    textColor: "#e6f0ff"
    edgeLabelBackground: "#0b1426"
  flowchart:
    curve: linear
---
flowchart LR
    Backend["Your backend"] -->|Create task| API["Hookd API"]
    API --> Database[("PostgreSQL")]
    Database --> Workers["Delivery workers"]
    Workers -->|HTTP request| Receiver["Receiver API"]
    Workers -->|Attempt result| Database
    Workers -->|Response body| Storage[("File storage")]

    classDef default fill:#112d4e,stroke:#386c9f,color:#e6f0ff;
```

Temporary failures are retried after a configured delay while attempts remain.
A receiver can accept a request even if Hookd loses the connection before getting
a response, so receivers must handle duplicate deliveries.

See [delivery processing](docs/delivery/README.md) for claiming, retries and recovery.

## Documentation

| Guide | Contents |
| --- | --- |
| [Docker deployment](docs/deployment/README.md) | First start, credentials, networking, updates and persistent data. |
| [Configuration](docs/configuration/README.md) | Workers, timeouts, storage limits and blocked destinations. |
| [HTTP API](docs/api/README.md) | Task creation, attempt history and response downloads. |
| [Delivery processing](docs/delivery/README.md) | Transactions, retries, recovery and delivery guarantees. |

## Project structure

The project follows Clean Architecture:

| Project | Responsibility |
| --- | --- |
| `Hookd.Domain` | Entities, repository interfaces and enums. |
| `Hookd.Application` | Delivery logic, DTOs, validation and mapping. |
| `Hookd.Persistence` | EF Core repositories, transactions and migrations. |
| `Hookd.Infrastructure` | Response body file storage. |
| `Hookd.API` | Endpoints, authentication, DI and background workers. |
| `Hookd.Tests` | Unit tests. |

## Stack

.NET 10 / ASP.NET Core, PostgreSQL, Entity Framework Core, AutoMapper,
FluentValidation, Serilog and xUnit.
