# Database design

The [EF model snapshot](../backend/ITSupportAPI/Migrations/ApplicationDbContextModelSnapshot.cs) is the reference for physical table names, column types and indexes.

```mermaid
erDiagram
    Departments o|--o{ Users : contains
    Departments o|--o{ Tickets : classifies
    Users ||--o{ Tickets : creates
    Users o|--o{ Tickets : handles
    Users ||--o{ Comments : writes
    Users ||--o{ TicketHistories : performs
    Users ||--o{ TicketAttachments : uploads
    Users ||--o{ Notifications : receives
    Tickets ||--o{ Comments : has
    Tickets ||--o{ TicketHistories : tracks
    Tickets ||--o{ TicketAttachments : contains
    Tickets o|--o{ Notifications : relates
    Departments {
        int Id PK
        string Name UK
        string Description
        bool IsActive
        datetime CreatedAt
    }
    Users {
        int Id PK
        string Email
        string FullName
        string Password
        string Role
        guid SessionVersion
        int DepartmentId FK
    }
    Tickets {
        int Id PK
        string Title
        string Description
        string Status
        string Category
        string Priority
        datetime CreatedAt
        datetime ResolvedAt
        int SlaTargetHours
        int UserId FK
        int AssignedToId FK
        int DepartmentId FK
    }
    Comments {
        int Id PK
        string Content
        datetime CreatedAt
        int TicketId FK
        int UserId FK
    }
    TicketHistories {
        int Id PK
        string Action
        datetime CreatedAt
        int TicketId FK
        int UserId FK
    }
    Notifications {
        int Id PK
        int TicketId FK
        int UserId FK
        string Type
        string Title
        string Message
        bool IsRead
        datetime ReadAt
        datetime CreatedAt
        string DeduplicationKey
    }
    TicketAttachments {
        int Id PK
        int TicketId FK
        int UploadedById FK
        string OriginalFileName
        string StoredFileName UK
        string ContentType
        long FileSize
        string SHA256Hash
        datetime CreatedAt
    }
```

Every table uses an identity `Id` primary key. Relationships are one-to-many with optional foreign keys where listed.

| Table | Purpose and notable fields | Nullable columns | Foreign keys and deletion behavior | Additional unique index |
| --- | --- | --- | --- | --- |
| `Departments` | Department name, description and active state | `Description` | Referenced by users and tickets with restrict semantics | `Name`, case-insensitive collation |
| `Users` | Identity, role, BCrypt hash in `Password`, revocation stamp in `SessionVersion` | `DepartmentId` | Department restricts deletion | None |
| `Tickets` | Incident details, owner, current assignee, resolution and SLA snapshot | `AssignedToId`, `DepartmentId`, `ResolvedAt`, `SlaTargetHours` | Owner, assignee and department restrict deletion | None |
| `Comments` | Incident discussion | None | Ticket and author cascade | None |
| `TicketHistories` | Incident activity and attachment audit entries | None | Ticket and actor cascade | None |
| `Notifications` | Recipient inbox, read status, SLA duplicate suppression | `TicketId`, `ReadAt`, `DeduplicationKey` | Recipient and related ticket cascade | `(UserId, DeduplicationKey)` filtered to non-null keys |
| `TicketAttachments` | Private-file metadata, size and SHA-256 | None | Ticket cascades and uploader restricts | `StoredFileName` |

`Users.Email` has no unique database index in the snapshot. Registration checks duplicates in a serializable transaction. Notifications also index recipient and creation order, including a read-status variant. Attachments index ticket and creation order. Attachment bytes live outside SQL. Physical cleanup is coordinated by the API and maintenance worker. [Backup and restore](attachments-and-backups.md)

## Historical values and migrations

`SlaTargetHours` captures the creation priority target. Editing a ticket's priority preserves the stored target. `DepartmentId` on a ticket captures the creator's active department at creation. Reassigning the creator to another department preserves that link, while renaming the referenced department changes its displayed name. Existing rows may have null department, SLA target or resolution time. Resolution metrics omit unknown durations.

The [migration chain](../backend/ITSupportAPI/Migrations) contains 12 migrations. The .NET 10 validation exercised fresh creation and upgrading an isolated `AddDepartments` database through `AddUserSessionVersion`, including record preservation and model snapshot checks.
