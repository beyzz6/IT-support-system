# IT Support System

[![Build, test and container smoke](https://github.com/beyzz6/IT-support-system/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/beyzz6/IT-support-system/actions/workflows/ci.yml)

## Project Overview

An IT service desk for logging incidents, assigning work, tracking service-level targets, and reporting operational results. The web workspace supports light and dark themes and adapts to mobile screens.

## Key Features

- Role-scoped dashboards, searchable incidents, comments, and change history.
- Account and department administration, technician analytics, and SLA monitoring.
- Private notification inbox and live refresh through SignalR.
- Authenticated file uploads and downloads, plus Excel and PDF reporting.

## Screenshots

The gallery shows the running app with synthetic records in an isolated SQL Server catalog.

![Operations Dashboard in light mode](docs/screenshots/dashboard-light.png)

| Workspace | Management | Other views |
| --- | --- | --- |
| [Incident workspace](docs/screenshots/incident-workspace.png) | [Users](docs/screenshots/user-management.png) | [Sign in](docs/screenshots/login.png) |
| [Incident detail](docs/screenshots/incident-detail.png) | [Departments](docs/screenshots/departments.png) | [Dark dashboard](docs/screenshots/dashboard-dark.png) |
| [Attachments](docs/screenshots/secure-attachments.png) | [Technician analytics](docs/screenshots/technician-analytics.png) | [Mobile dashboard](docs/screenshots/dashboard-mobile.png) |
| [Notifications](docs/screenshots/notifications.png) | [SLA management](docs/screenshots/sla-management.png) | [Reports](docs/screenshots/reports.png) |

## System Architecture

React sends REST and SignalR requests to ASP.NET Core. EF Core persists domain records in SQL Server. The API stores attachment bytes in a private filesystem directory and uses ClamAV in deployment. Nginx serves the SPA and proxies API and hub traffic in Compose. [Architecture and request flows](docs/architecture.md)

## Technology Stack

ASP.NET Core and .NET 10 LTS, EF Core and JWT Bearer 10.0.15, SQL Server 2022 in Compose, SignalR, React, Vite, Axios, Bootstrap, ClosedXML 0.105.1, PDFsharp/MigraDoc 6.2.4, Nginx, ClamAV, Docker Compose, xUnit, Playwright, and GitHub Actions.

## Database Design

SQL Server stores users, departments, tickets, comments, ticket history, notifications, and attachment metadata. EF migrations define the schema and relations. [ER diagram and data rules](docs/database.md)

## User Roles and Permissions

| Role | Incident scope | Additional access |
| --- | --- | --- |
| Employee | Own incidents | Create incidents, comment, manage their own attachments within scope |
| Technician | Assigned incidents | Update working incidents, comment, and resolve assigned work |
| Admin | All incidents | Assign technicians, manage accounts and departments, view SLA and analytics, export reports |

The API enforces role and resource access. The web navigation reflects those permissions.

## Incident Lifecycle

Incidents start as `New`. The workspace supports `Pending`, `In Progress`, `Resolved`, and `Closed`. Resolution records UTC time when entering `Resolved` from an unresolved status. Closing a resolved incident preserves it. Direct closure without prior resolution leaves the time unknown. Reopening clears it. [Demo workflow](docs/demo.md)

## SLA Management

Creation snapshots the priority target. Critical, High, Medium, and Low targets are 4, 8, 24, and 72 hours. Open incidents become at risk at 75% of the target and breach after the deadline. Compliance compares measurable resolved incidents with their recorded targets.

## Department Management

Admins create, edit, activate, and deactivate departments, and assign or clear a user's department. A new incident records the creator's active department at creation. Moving the user later preserves the incident association.

## Analytics and Reporting

Technician metrics follow the current assignee and support incident creation-date filtering. Unknown resolution times are excluded from averages. Reports include incidents, technician performance, SLA compliance, workload, priority distribution, category distribution, and executive summary. Preview and Excel/PDF exports use the same report service.

## Real-Time Notifications

SignalR sends refresh hints to account/session addresses. Authorized REST requests retrieve the inbox and unread count. Notifications cover events such as assignment, comments, and SLA breaches.

## Secure File Attachments

The API validates file type and size, stages bytes outside the web root, and records a SHA-256 digest. Deployment requires the scanner. Authorized downloads verify a private snapshot before serving it. [Storage and coordinated backups](docs/attachments-and-backups.md)

## Security Architecture

JWT validation checks signature, expiry, current role, and SQL-backed session version. Passwords use BCrypt. Password changes, role changes, and explicit session revocation invalidate earlier tokens. Sensitive operations enforce resource scope, rate limits, or concurrency limits as appropriate. [Security operations](docs/security-and-testing.md)

## Automated Testing

The [verified .NET 10 run](https://github.com/beyzz6/IT-support-system/actions/runs/47406469062) passed 39 unit, 14 isolated SQL Server integration, and 2 Chrome E2E tests, with zero failures or skips. Local unit coverage was 5.27% line and 19.00% branch. Local integration coverage was 85.44% line and 45.49% branch. [Run the suites locally](docs/security-and-testing.md#run-the-suites)

## CI/CD Pipeline

Pushes and pull requests run Release build, lint, tests, separate coverage collection, dependency audits, Docker builds, and private Compose smoke checks. Image publication and deployment are manual release concerns. [Workflow](.github/workflows/ci.yml)

## Getting Started

Use .NET 10 SDK, Node.js 24, and a dedicated development SQL Server catalog. From the root, run `npm ci`, `npm --prefix frontend ci`, and `dotnet tool restore`. Set development configuration and initialize the dedicated catalog as described in the [native development guide](docs/deployment.md#native-development). For SQL-backed automated tests, use the isolation commands in the [testing guide](docs/security-and-testing.md#run-the-suites).

## Docker Deployment

Use the [Compose demo instructions](docs/deployment.md) to create secret files and initialize the first Admin. The demo listens at `http://localhost:8080`. GitHub Actions verified the Linux Compose stack. Local Windows lacked Docker during this validation. The [production template](compose.production.yaml) requires external SQL, TLS, and independently provisioned secrets.

## Environment Configuration

Use [.env.example](.env.example) for Compose variable names and the [deployment guide](docs/deployment.md) for secret file contents, SQL encryption, token configuration, and browser origins.

## Project Structure

| Path | Responsibility |
| --- | --- |
| `backend/ITSupportAPI` | Controllers, services, EF entities and migrations |
| `backend/tests` | xUnit unit and SQL Server integration suites |
| `frontend/src` | React pages, role-scoped routes, components and clients |
| `frontend/tests/e2e` | Chrome workflows |
| `deploy`, `scripts`, `.github/workflows` | Proxy/scanner configuration and verification |
| `docs` | Technical guides, gallery, demo and portfolio materials |

## API Documentation

The [API reference](docs/api.md) covers endpoint contracts, roles, validation, and development Swagger. [Release notes draft](docs/release-notes-v1.0.0.md)

## Known Limitations

The deployment was validated on a single Linux CI host. A public production deployment has not been performed. Multi-instance notification delivery needs a backplane, rate limits are per process, and unit coverage remains limited. The repository currently has no declared project license.

## Future Improvements

Expand business-rule unit coverage, test TLS and rollback with a production-like target, and validate a shared storage and pub/sub design before scaling horizontally.
