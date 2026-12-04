# System architecture

## High-level system architecture

```mermaid
flowchart LR
    User[Browser] --> Nginx[Nginx]
    Nginx --> React[React static assets]
    Nginx --> API[ASP.NET Core API and SignalR]
    API --> SQL[(SQL Server)]
    API --> Store[(Private attachment storage)]
    API --> AV[ClamAV]
```

## Backend layer architecture

```mermaid
flowchart TD
    Request[REST request] --> Middleware[Headers, JWT, CORS, rate limits]
    Middleware --> Controllers[Controllers and DTO validation]
    Controllers --> Domain[Domain rules and services]
    Controllers --> EF[ApplicationDbContext]
    Domain --> EF
    Domain --> Exports[Excel and PDF renderers]
    Workers[SLA and cleanup workers] --> Domain
    EF --> SQL[(SQL Server)]
```

Some controllers query EF Core directly and others delegate to services. Report generation shares the incident metrics and SLA rules.

## Docker deployment architecture

```mermaid
flowchart LR
    Host[Host loopback port 8080] --> Proxy[Nginx on ingress and private networks]
    Proxy --> Backend[API in ClamAV network namespace]
    Backend --> AV[ClamAV loopback TCP]
    Backend --> SQL[SQL Server on private network]
    Migration[One-shot migration] --> SQL
    Backend --> Files[(Attachment volume)]
    SQL --> Data[(SQL volume)]
    AV --> Signatures[(Signature volume)]
    AV --> Updates[Signature updates network]
```

The production template uses HTTPS and an external SQL Server with certificate verification. [Deployment guide](deployment.md)

## JWT authentication flow

```mermaid
sequenceDiagram
    participant B as Browser
    participant A as API
    participant D as SQL Server
    B->>A: Submit credentials over HTTP transport
    A->>D: Load account and BCrypt hash
    A-->>B: Signed JWT after password verification
    B->>A: Send Bearer JWT
    A->>A: Verify signature, issuer, audience and expiry
    A->>D: Check current role and session version
    A->>A: Evaluate role and record access
    A-->>B: Authorized result or access error
```

Production requires HTTPS. The local demo uses host loopback HTTP.

## Incident creation flow

```mermaid
sequenceDiagram
    participant E as Employee
    participant A as API
    participant D as SQL Server
    participant H as SignalR
    E->>A: POST incident details
    A->>A: Normalize priority and determine SLA target
    A->>D: Read creator department and save incident plus history
    A->>D: Persist notifications
    A->>H: Publish refresh hint
    A-->>E: Return created incident
```

## Technician assignment flow

```mermaid
sequenceDiagram
    participant M as Admin
    participant A as API
    participant D as SQL Server
    participant N as Notification delivery
    M->>A: PUT incident assignment
    A->>D: Check incident and selected technician role
    A->>D: Save assignment, audit and notifications
    A->>N: Publish to affected session addresses
    A-->>M: Return updated assignment or conflict
```

## SignalR notification flow

```mermaid
sequenceDiagram
    participant W as Workspace
    participant H as Notification Hub
    participant A as Authorized API
    participant D as SQL Server
    W->>H: Connect using authenticated session
    A->>D: Persist notification
    A->>H: Publish notification hint to session address
    H-->>W: NotificationsChanged
    W->>A: Fetch unread count and inbox
    A->>D: Apply current account and incident scope
    A-->>W: Return authorized records
```

## Secure attachment upload flow

```mermaid
flowchart TD
    Access[Check actor and incident scope] --> Validate[Validate one file and allowed content]
    Validate --> Stage[Stage private bytes and calculate SHA-256]
    Stage --> Scan[Scan with ClamAV in deployment]
    Scan -->|Rejected or unavailable| Remove[Remove staged file and fail upload]
    Scan -->|Accepted| Commit[Recheck scope and quota, save metadata and audit]
    Commit -->|Committed| Notify[Publish refresh hint]
```

## CI/CD pipeline

```mermaid
flowchart LR
    Commit[Push or pull request] --> Restore[Restore dependencies]
    Restore --> Build[Release build and lint]
    Build --> Tests[Unit, isolated SQL and Chrome]
    Tests --> Coverage[Separate coverage artifacts]
    Tests --> Audit[Frontend build and dependency audits]
    Audit --> Smoke[Docker build and private Compose smoke]
```

The workflow ends after verification. Release publication and production rollout are manual procedures.
