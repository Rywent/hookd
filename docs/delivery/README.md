# Delivery processing

[Documentation](../README.md)

## Task creation

Requests are validated before saving. A configured blocked origin is rejected
with `400`. An idempotency key can return an existing task or produce a conflict
if the request parameters differ.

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
    Request["POST task"] --> Validate{"Valid and allowed?"}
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

## Claiming a task

Each worker reads due `Pending` or `Retrying` tasks in creation order, within the
configured batch size. A task must have attempts remaining and no assigned worker.
An empty batch causes the worker to wait for `IdleDelay` before checking again.

Workers can read the same candidates. An atomic database update determines
which worker owns a task; workers that lose the claim skip it. The claim,
attempt counter and new attempt record commit in one transaction.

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

HTTP calls and file writes happen after the transaction commits. Database locks
are not held while waiting for the receiver.

## Sending and retries

Before each send, the destination is checked against the policy loaded at
startup. A blocked task finishes as `Failed` without making an HTTP request.
Its prepared attempt is recorded and counts toward the attempt limit.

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
    Policy{"Destination allowed?"} -->|Yes| Send["Send HTTP request"]
    Policy -->|No| Blocked["Blocked destination"]
    Blocked --> Outcome
    Send -->|Headers received| Body["Capture raw response body"]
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
    class Policy,Outcome decision;
    class Success,Retry,Failed result;
```

HTTP 2xx marks delivery as `Succeeded`. Network errors, timeouts and HTTP 408,
429 or 5xx schedule a retry after `RetryDelay` while attempts remain. Other
unsuccessful responses, blocked destinations and exhausted tasks become `Failed`.
The attempt limit includes the first delivery. Retries use a fixed delay.

Response bytes are streamed to a temporary file. Only a completed capture is
published for download. A capture failure is stored separately and does not erase
a known HTTP status; a successful delivery is not retried just because its body
could not be saved.

After processing, the attempt result and task state are saved, and `WorkerId`
is cleared. A failed delivery does not stop the rest of the batch.

## Startup recovery

A shutdown can interrupt delivery after the preparation transaction commits.
On startup, unfinished attempts whose tasks are `InProgress` are closed with an
unknown outcome. Tasks with attempts remaining are scheduled for retry;
exhausted tasks become `Failed`. The interrupted attempt still consumes an attempt.

Recovery assumes one application instance per database. Several worker loops
inside that process are supported; recovery is not safe for multiple application
instances sharing the same database.

## Duplicate delivery

A receiver may accept the request before the connection is lost or Hookd stops.
There is no way to infer the receiver's business outcome from that interruption.
Retrying can deliver the same event again, so receivers must deduplicate events
or make their handlers idempotent. Task creation keys do not provide exactly-once
delivery.
