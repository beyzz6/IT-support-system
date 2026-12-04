# Portfolio materials

## English CV summary

Built an IT service desk with ASP.NET Core .NET 10, React and SQL Server. It supports role-scoped incident workflows, SLA monitoring, department management, live notifications and secure reporting exports.

### Technical CV bullets

- Implemented resource-level authorization and SQL-backed JWT session revocation for Admin, Technician and Employee roles.
- Built a SignalR notification flow, private attachment storage with SHA-256 verification, and ClamAV scanning in deployment.
- Delivered Excel/PDF reporting, EF migrations and Docker Compose verification with xUnit, isolated SQL Server tests and Chrome Playwright in GitHub Actions.

## Türkçe proje açıklaması

ASP.NET Core .NET 10, React ve SQL Server ile çalışan IT destek sistemi geliştirdim. Çalışanlar incident açıp dosya ekleyebiliyor, teknisyenler atanan işleri yönetebiliyor ve yöneticiler SLA, departman, analitik ve rapor ekranlarını kullanabiliyor. GitHub Actions, izole SQL Server ve Chrome ile iş akışlarını doğruluyor.

## LinkedIn post in English

I built an IT Support System that follows an incident from employee submission through technician assignment, resolution and reporting. It uses .NET 10 LTS, React, SQL Server and SignalR. I focused on record-level access, JWT session revocation, and attachment integrity. The repository includes a Docker Compose demo and automated tests. The verified .NET 10 run passed 55 tests and the private Compose smoke check. [Project repository](https://github.com/beyzz6/IT-support-system)

## Türkçe LinkedIn paylaşımı

Çalışanın destek talebi açmasından teknisyen atamasına, çözüme ve raporlamaya kadar uzanan bir IT Support System geliştirdim. .NET 10 LTS, React, SQL Server ve SignalR kullandım. Kayıt bazlı yetkilendirme, JWT oturum iptali ve dosya bütünlüğüne odaklandım. Proje, Docker Compose demosu ve otomatik testlerle birlikte GitHub’da. Doğrulanan .NET 10 koşusunda 55 test ve izole Compose kontrolü geçti. [Proje deposu](https://github.com/beyzz6/IT-support-system)

## 30-second interview introduction

I built a service desk where an employee can report an incident, an admin assigns it, and a technician resolves it. The system captures SLA targets and provides analytics and Excel/PDF reports. I used .NET 10, React, SQL Server and SignalR, with server-side access checks and verified private attachments. I validated the workflow with xUnit, real SQL Server, Chrome and a Linux Compose run.

## Two-minute technical introduction

The application uses a React SPA and ASP.NET Core controllers, with EF Core on SQL Server. Scope is enforced in the API. Employees access their incidents, technicians access assigned work, and admins manage the workspace. JWT validation compares role and session version against SQL Server, which lets password and role changes invalidate earlier tokens.

Incidents capture priority-based SLA targets and active department association at creation. The status transition records resolution time in UTC and clears it on reopen. Reports reuse SLA and incident metrics, and technician reporting explicitly follows the current assignee. SignalR sends a refresh hint to an account/session address. The browser fetches the inbox through authorized REST calls.

Attachment bytes are private. The upload pipeline validates content, calculates SHA-256, scans in deployment and records metadata and audit entries. Downloads check a verified snapshot before returning bytes. Docker Compose combines Nginx, API, SQL Server and ClamAV, and CI verifies migration, Chrome workflows, dependency audits and container behavior. The project is a verified portfolio demo with a separate production template.

## 25 technical interview questions and answers

1. **Why use both role and resource checks?** Roles establish capabilities and record checks constrain which incident, comment, attachment or notification the actor can reach.
2. **How are passwords stored?** BCrypt hashes are stored in `Users.Password`. Account response projections omit the hash.
3. **How does JWT revocation persist?** The JWT contains a session version that must match SQL Server. Revocation updates that version.
4. **Which actions revoke tokens?** A password change, actual role change or explicit revoke-sessions call rotates the account version.
5. **What happens on ordinary sign out?** The browser clears its local token. Account-wide server-side invalidation uses the explicit revocation endpoint.
6. **What makes a notification private?** Delivery targets an account/session address and the authorized REST inbox checks recipient and resource scope.
7. **Why send only a refresh hint over SignalR?** The client can re-fetch current authorized data through REST without private event payloads on the socket.
8. **How does SignalR scale?** A multi-instance deployment needs a backplane or managed equivalent for cross-instance delivery.
9. **When is an SLA target recorded?** At incident creation, based on normalized priority. Later priority edits preserve that saved target.
10. **What counts as an SLA breach?** Open incidents breach after their target deadline. Measurable resolution at the deadline meets the SLA.
11. **How is reopening represented?** It clears the resolution timestamp while keeping the saved target.
12. **Why can a closed incident have an unknown duration?** Legacy records and incidents closed directly can lack a recorded resolution time.
13. **How are department changes handled historically?** An incident stores the creator's active department association at creation. Moving the user preserves the link.
14. **What does technician performance measure?** Incident workload and outcome metrics for the current assignee. It does not identify the historical resolver.
15. **How are team resolution rates aggregated?** The calculation divides total resolved incidents by total assigned incidents.
16. **How do exports stay consistent with preview?** Both use the same filtered report-building service and shared SLA calculations.
17. **How is Excel formula injection reduced?** The exporter writes untrusted strings as cell values and never assigns them to a formula property.
18. **Why keep attachment bytes out of SQL?** The filesystem stores bytes privately while SQL preserves authorization relationships, audit data and integrity metadata.
19. **How does download integrity work?** The app hashes a private snapshot and compares it with the stored SHA-256 before serving the data.
20. **What happens if scanning fails?** The deployment upload fails closed and removes staged bytes before any successful metadata commit.
21. **How do you handle SQL and filesystem consistency?** Stage the file before committing metadata and let coordinated deletion and orphan cleanup handle uncertain outcomes. Back up SQL and files together.
22. **How does Nginx protect the application boundary?** It is the published entry point, proxies API and WebSocket traffic, and logs request metadata without query tokens.
23. **How is test data isolated?** Startup requires a generated catalog identity, verifies the connection and uses matching private storage in the OS temporary directory.
24. **How are migrations applied?** An explicit one-shot deployment command takes a SQL session lock, applies pending EF migrations and exits before API readiness.
25. **What does CI verify?** Release build, lint, tests, separate coverage, dependency audits, image builds and private Compose behavior.
