# v1.0.0 release notes draft

## Highlights

- Role-scoped service desk for Employees, Technicians and Admins.
- Incident tracking, assignment, SLA targets, department management and notifications.
- Seven report types with Excel and PDF downloads.
- Private attachments with deployment scanning and verified downloads.
- Responsive light and dark workspace and a .NET 10 LTS backend.
- Docker Compose demo, automated CI, and an architecture, API and database reference.

## Verification

The .NET 10 baseline passed 39 unit tests, 14 SQL Server integration tests and 2 Chrome E2E tests. The Linux runner verified Docker image build and private Compose operation, including WebSocket notification delivery, PDF Turkish text extraction and real ClamAV clean/EICAR behavior. [Baseline verification](https://github.com/beyzz6/IT-support-system/actions/runs/47406469062)

## Running and upgrading

Start with the [deployment guide](deployment.md). The demo uses its own SQL catalog and volumes. Existing deployments should create a coordinated database and attachment backup and validate migrations and rollback in isolation. The .NET 10 upgrade added no schema migration.

## Limitations

Windows Docker was unavailable during local verification. The production template still requires target-specific TLS, external SQL, credential management and recovery validation. A public deployment and project license declaration are outside this draft.
