<h1 align="center">
  <img src="docs/assets/hookd-logo.svg" alt="Hookd" width="320" />
</h1>

<p align="center">Self-hosted webhook delivery</p>

<p align="center">
  <a href="https://github.com/Rywent/hookd/releases/latest">
    <img src="https://img.shields.io/github/v/release/Rywent/hookd?style=flat-square&amp;label=release&amp;labelColor=0b1426&amp;color=1d4e89" alt="Latest Hookd release" />
  </a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/C%23-14-512BD4?style=flat-square&amp;labelColor=0b1426" alt="C# 14" />
  <img src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&amp;logo=dotnet&amp;logoColor=white&amp;labelColor=0b1426" alt=".NET 10" />
  <img src="https://img.shields.io/badge/ASP.NET%20Core-10-1d4e89?style=flat-square&amp;labelColor=0b1426" alt="ASP.NET Core 10" />
</p>

<p align="center">
  <img src="https://img.shields.io/badge/PostgreSQL-18-416995?style=flat-square&amp;logo=postgresql&amp;logoColor=white&amp;labelColor=0b1426" alt="PostgreSQL 18" />
  <img src="https://img.shields.io/badge/EF%20Core-10-512BD4?style=flat-square&amp;labelColor=0b1426" alt="Entity Framework Core 10" />
  <img src="https://img.shields.io/badge/Docker%20Compose-1d63ed?style=flat-square&amp;logo=docker&amp;logoColor=white" alt="Docker Compose" />
  <img src="https://img.shields.io/badge/OpenAPI-1d4e89?style=flat-square" alt="OpenAPI" />
</p>

<p align="center">
  <img src="https://img.shields.io/badge/AutoMapper-17-1d4e89?style=flat-square&amp;labelColor=0b1426" alt="AutoMapper 17" />
  <img src="https://img.shields.io/badge/FluentValidation-12-1d4e89?style=flat-square&amp;labelColor=0b1426" alt="FluentValidation 12" />
  <img src="https://img.shields.io/badge/Serilog-4-1d4e89?style=flat-square&amp;labelColor=0b1426" alt="Serilog 4" />
  <img src="https://img.shields.io/badge/xUnit-2-1d4e89?style=flat-square&amp;labelColor=0b1426" alt="xUnit 2" />
  <img src="https://img.shields.io/badge/Moq-4-1d4e89?style=flat-square&amp;labelColor=0b1426" alt="Moq 4" />
</p>

<p align="center">
  <a href="docs/deployment/README.md"><strong>Get started</strong></a>
  &nbsp;·&nbsp;
  <a href="docs/api/README.md">HTTP API</a>
  &nbsp;·&nbsp;
  <a href="docs/configuration/README.md">Configuration</a>
  &nbsp;·&nbsp;
  <a href="LICENSE">MIT License</a>
</p>

---

Your backend submits delivery tasks through the API. Hookd stores them in
PostgreSQL, sends each HTTP request and records the result. Response bodies are
saved as files and can be downloaded by attempt ID.

## Features

- Scheduled delivery and retries for network errors, timeouts and HTTP 408, 429 or 5xx.
- Concurrent workers with atomic task claiming and recovery after a restart.
- Idempotency keys to prevent duplicate task creation.
- Attempt history with HTTP status, errors and duration.
- Response body downloads without text decoding.
- Per-task timeouts, response size limits and configurable destination blocking.
- API key authentication.

## Create a task

Submit this body to `POST /api/WebhookTasks` with your `X-Api-Key` header:

```json
{
  "eventType": "order.created",
  "targetUrl": "https://receiver.example.com/webhooks/orders",
  "payload": "{\"orderId\":123}"
}
```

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
