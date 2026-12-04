# API reference

In the Compose demo, use `http://localhost:8080`. JSON fields use camel case. Protected requests use `Authorization: Bearer <token>`. The tables list success and operation-specific statuses. Protected routes also return `401` for missing, expired or revoked tokens and `403` for disallowed roles or resource scope. Model binding errors return `400`. Integer route identifiers refer to the named resource. Responses below summarize their contents.

Swagger UI (`/swagger`) and its OpenAPI document (`/swagger/v1/swagger.json`) are available only when the API runs in `Development`. The Swagger configuration includes a Bearer scheme. [Controller source](../backend/ITSupportAPI/Controllers)

## Authentication

| Method and route | Access | Body and validation | Response |
| --- | --- | --- | --- |
| `POST /api/Auth/register` | Public | `fullName`, `email`, `password`. Email format and length, name length and printable content, password 12–72 UTF-8 bytes | `200` Employee account summary, `400` invalid input, `409` duplicate, `429` rate limit |
| `POST /api/Auth/login` | Public | `email`, `password`. Valid email and bounded fields | `200` JWT and user identity, `400` invalid body, `401` invalid credentials, `429` rate limit |
| `POST /api/Auth/password` | Authenticated | `currentPassword`, `newPassword`. Current password must match and new password meets registration policy | `204` changed and prior sessions revoked, `400` invalid new password, `401` current credential or session rejected, `429` rate limit |
| `POST /api/Auth/revoke-sessions` | Authenticated | No body | `204` all existing account tokens invalidated, `401` session invalid or concurrently changed |

## Incidents

The following routes use `/api/Incident`. `/api/Ticket` is an alias for this controller. Scope means Admin sees all, Employee sees owned incidents, and Technician sees assigned incidents. Create is available to authenticated users.

| Method and suffix | Access | Input and validation | Response |
| --- | --- | --- | --- |
| `GET /` | Scoped | Optional `search`, `status`, `priority`, `category`, `departmentId` query | `200` incident list with SLA and assignment |
| `GET /{id}` | Scoped | Incident ID | `200` incident detail with history, `404` missing |
| `POST /` | Authenticated | `title`, `description`, `category`, `priority`. Recognized priority required | `200` created incident, `400` invalid priority |
| `PUT /{id}` | Scoped Admin or Technician | JSON ticket fields `title`, `description`, `category`, `priority`, `status`. Existing SLA and department are preserved | `200` updated ticket, `404` missing, `409` concurrent change |
| `PUT /{id}/status` | Scoped Admin or Technician | `status`, optional `comment`. Supported status required | `200` update message and status, `400` invalid status, `404` missing, `409` conflict |
| `PUT /{id}/assign` | Admin | `technicianId`, which must identify a Technician | `200` assignment result, `400` invalid technician, `404` missing incident, `409` conflict |
| `PUT /{id}/complete` | Technician or Admin | No body. Technician must be the assignee | `200` completion result, `400` assignment mismatch, `404` missing, `409` conflict |
| `DELETE /{id}` | Admin | No body | `200` deletion message, `404` missing, `409` conflict |
| `GET /my-assigned-tickets` | Technician or Admin | No parameters | `200` incidents assigned to current account |
| `GET /technicians` | Admin | No parameters | `200` technician ID, name and email list |
| `GET /dashboard` | Scoped | Optional `departmentId` | `200` role-scoped counts and SLA compliance |
| `GET /me` | Authenticated | No parameters | `200` current identity and role |
| `GET /admin-panel` | Admin | No parameters | `200` welcome message |

## Comments and attachments

| Method and route | Access | Input and validation | Response |
| --- | --- | --- | --- |
| `GET /api/Comment/{ticketId}` | Incident scope | Ticket ID | `200` comments with author, `404` missing incident |
| `POST /api/Comment/{ticketId}` | Incident scope | `content`, nonblank | `200` created comment, `400` blank, `404` missing incident |
| `GET /api/Incident/{ticketId}/attachments` | Incident scope | Ticket ID | `200` file metadata list, `404` missing incident |
| `POST /api/Incident/{ticketId}/attachments` | Incident scope | Multipart with exactly one field named `file`. Content allowlist, signature checks, deployment scan, 10 MiB per file and up to 10 files or 50 MiB per incident | `201` metadata and location, `400` invalid/rejected, `404` missing, `409` quota, `413` oversized request, `429` busy, `503` scanner/storage unavailable |
| `GET /api/Incident/{ticketId}/attachments/{attachmentId}/download` | Incident scope | Both IDs must match. SHA-256 verified before sending | `200` attachment bytes, `404` missing or failed integrity, `429` busy, `503` storage unavailable |
| `DELETE /api/Incident/{ticketId}/attachments/{attachmentId}` | Scoped uploader or Admin | Both IDs must match | `204` deleted, `404` missing |

## Users and departments

All entries require Admin. No user response contains a password hash.

| Method and route | Input and validation | Response |
| --- | --- | --- |
| `GET /api/User` | None | `200` account summaries |
| `PUT /api/User/{id}/role` | `role` is Admin, Technician or Employee. Self-change is rejected | `200` role result, `400` invalid/self-change, `404` missing, `409` assignment or concurrency conflict |
| `GET /api/Department` | None | `200` department summaries |
| `POST /api/Department` | `name` 1–100 characters and optional `description` up to 500 | `200` created department, `400` invalid, `409` duplicate |
| `PUT /api/Department/{id}` | Same fields as create | `200` updated department, `400` invalid, `404` missing, `409` duplicate |
| `PUT /api/Department/{id}/active` | Required Boolean `isActive` | `200` department, `404` missing |
| `PUT /api/Department/users/{userId}` | Required `departmentId`, with `null` to clear. Department must be active | `200` user ID and department ID, `404` missing, `409` inactive |
| `GET /api/Department/{id}/users` | Use ID `0` for unassigned | `200` user summaries, `404` missing department |
| `GET /api/Department/statistics` | None | `200` per-department incident aggregates including unassigned |

## Analytics, SLA and reporting

All entries require Admin. Dates use `YYYY-MM-DD` and refer to incident creation. A reversed range is rejected. Report filters include `type`, `from`, `to`, `technicianId`, `priority`, `status`, `category`, and `departmentId`. The report service bounds the underlying dataset and previews at most 50 rows per report section.

| Method and route | Input | Response |
| --- | --- | --- |
| `GET /api/Analytics/technicians` | Optional `from`, `to`, `departmentId` | `200` team and current-assignee metrics, `400` invalid dates |
| `GET /api/Sla/summary` | Optional `from`, `to`, `priority`, `technicianId`, `status`, `search`, `departmentId` | `200` counts and compliance, `400` invalid dates |
| `GET /api/Sla/incidents` | Same as summary | `200` per-incident SLA evaluations, `400` invalid dates |
| `GET /api/Reports/options` | None | `200` report types and filter choices, `429` busy |
| `GET /api/Reports/preview` | Report filters | `200` bounded structured preview, `400` invalid input/oversize, `429` busy |
| `GET /api/Reports/export/excel` | Report filters | `200` XLSX download, `400` invalid input/oversize, `429` busy |
| `GET /api/Reports/export/pdf` | Report filters | `200` PDF download, `400` invalid input/oversize, `429` busy |

Synthetic request examples:

```http
POST /api/Incident
Content-Type: application/json
Authorization: Bearer <token>

{"title":"VPN disconnects","description":"Synthetic demo incident","category":"Network","priority":"P2 - High"}
```

```http
GET /api/Reports/export/excel?type=incidents&from=2026-01-01&to=2026-01-31
Authorization: Bearer <token>
```

## Notifications and health

| Method and route | Access | Input | Response |
| --- | --- | --- | --- |
| `GET /api/Notifications` | Authenticated | `page` 1–1,000,000, `pageSize` 1–100, optional `isRead` | `200` scoped page, `400` invalid query |
| `GET /api/Notifications/unread-count` | Authenticated | None | `200` scoped unread count |
| `PUT /api/Notifications/{id}/read` | Authenticated recipient | Notification ID | `204` read, `404` missing or outside scope |
| `PUT /api/Notifications/read-all` | Authenticated | None | `204` scoped inbox marked read |
| `POST /hubs/notifications/negotiate` | Authenticated | SignalR negotiation options | SignalR negotiation JSON |
| `GET /hubs/notifications` | Authenticated | SignalR transport connection | WebSocket upgrade or negotiated transport |
| `GET /health/live` | Public | None | `200` process live |
| `GET /health/ready` | Public | None | `200` ready or `503` dependency unavailable |

The notification hub publishes refresh and session invalidation hints. Use the REST inbox to obtain notification content.
