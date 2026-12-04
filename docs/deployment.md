# Deployment

## Topology

The demo Compose project includes an Nginx frontend, an ASP.NET Core API, SQL Server 2022 Developer and ClamAV. Nginx serves the Vite build and proxies same-origin API and SignalR traffic. The API shares the ClamAV network namespace so the scanner can bind to loopback. SQL has a private network and a named data volume. Attachments and ClamAV signatures use separate named volumes. ClamAV has egress for signature updates. Demo Nginx publishes only `127.0.0.1:8080`. The demo API accepts only the `sql` service and `ITSupport_Docker` catalog.

The production file targets an externally provisioned, licensed SQL Server with a validated certificate and its own application database. Nginx terminates TLS. The API trusts one configured proxy IP and one forwarded hop, and Nginx replaces inbound forwarding headers. Ensure the Compose subnet is available on the host before selecting it. A second network allows SQL traffic and ClamAV signature downloads. No SQL, API or scanner ports are published.

## Prerequisites

Use Docker Engine with Linux containers and Compose v2. SQL Server 2022 containers require x86-64 and sufficient memory. On Windows, the machine operator can enable Docker Desktop's Linux backend following the vendor requirements. The demo targets .NET 10 LTS, Node.js 24 LTS, SQL Server 2022, stable Nginx and ClamAV 1.4 LTS. Rebuild regularly and use tested manifest digests for production releases. Review SQL Server licensing before setting `ACCEPT_EULA=Y`.

GitHub Actions verified the Linux Compose demo. Docker was unavailable in the local Windows validation environment. A public production rollout has not been performed. [Verified Compose run](https://github.com/beyzz6/IT-support-system/actions/runs/47406469062)

## Native development

Install a .NET 10 SDK and Node.js 24, then run `dotnet tool restore`, `npm ci`, and `npm --prefix frontend ci` from the root. Use a dedicated development SQL catalog. Set `ConnectionStrings__DefaultConnection` privately, set `Jwt__Issuer` and `Jwt__Audience` to development identifiers, and configure the signing key with [.NET User Secrets](security-and-testing.md#jwt-startup-rotation-and-logout). For first-time setup, point EF explicitly at the dedicated catalog and run `dotnet tool run dotnet-ef database update --project backend/ITSupportAPI --startup-project backend/ITSupportAPI` with `ASPNETCORE_ENVIRONMENT=Development`. Run the backend with `dotnet run --project backend/ITSupportAPI --launch-profile http` and the frontend with `npm --prefix frontend run dev`. Set `VITE_API_BASE_URL` to the API origin plus `/api` if the default does not match your launch profile. For a reproducible Admin walkthrough use the Compose bootstrap below.

## Demo configuration and start

Copy `.env.example` to a private environment file or set the variables in the shell. Store the following secret values as separate read-only files. Keep the directory inaccessible to other host users and grant only the relevant container UID access to each mount. Compose file secrets are bind mounts on local Engine, so review host ownership and ACLs as well as the container permissions. The API uses UID 1654. Use a fresh database volume for each demo environment.

- `SQL_PASSWORD_FILE` contains a generated strong SQL administrator password.
- `SQL_CONNECTION_FILE` contains the same password in a connection string for `Server=sql;Database=ITSupport_Docker;User ID=sa;Password=<generated>;Encrypt=True;TrustServerCertificate=True`. This private demo uses its own self-signed SQL Server certificate. Production requires certificate validation.
- `JWT_KEY_FILE` contains a Base64-encoded CSPRNG key, for example one created with `openssl rand -base64 48` redirected straight to the file. Never share or commit it.

Run `docker compose config --quiet`, then `docker compose up --build --wait`. The one-shot migration service waits for a successful SQL query. The API waits for migration and working ClamAV signatures. The frontend starts after API readiness. Open `http://localhost:8080`. Use `docker compose stop` to stop while retaining named volumes. When recreating ClamAV, recreate the API with it because their network namespace is shared. Use `docker compose up -d --wait` after changes.

## Initial administrator and migrations

Provision the first Admin explicitly. Use a separate read-only file containing a newly generated password of at least 16 characters and at most 72 UTF-8 bytes. Set a new email address under your control. Example from a shell with an absolute secret path:

```sh
docker compose run --rm --no-deps \
  --volume /private/admin-password:/run/bootstrap/admin-password:ro \
  --env Deployment__AdminEmail=operations@example.invalid \
  --env Deployment__AdminPasswordFile=/run/bootstrap/admin-password \
  migrate --operation=provision-admin
```

The operation rejects existing Admins and duplicate emails. Remove the bootstrap file through your secret-management procedure once the account is verified. Never use the example email as a shared operational account.

The API itself does not migrate at startup. The migration command can be rerun. It takes a SQL session lock in `master` keyed by the target database. Use the same operation on every deployment so concurrent migrators coordinate. Provision the production catalog ahead of time and separate the migration identity from the runtime identity. Grant the migration identity the schema-changing rights it needs and the runtime identity access to application data and migration history with no schema-changing privileges. Create a coordinated backup first, run the one-shot migration, then deploy the tested application images.

## Production and rollback

The backend targets .NET 10 LTS. For local EF tooling, run `dotnet tool restore` from the repository root and use `dotnet tool run dotnet-ef`. The manifest matches the application's EF Core patch. Use a current .NET 10 SDK. [Microsoft .NET support lifecycle](https://dotnet.microsoft.com/en-us/platform/support/policy)

Prepare separate secret files and use `docker compose --env-file /private/production.env -f compose.production.yaml`. Supply `API_IMAGE` and `FRONTEND_IMAGE` as tested digests. Set `PUBLIC_ORIGIN` to the exact HTTPS origin and configure issuer and audience. Set the server certificate and private-key paths through `TLS_CERTIFICATE_FILE` and `TLS_KEY_FILE`; the Nginx UID needs read access. For external SQL, install the issuing CA in the API and migration image trust stores as needed. Use `Encrypt=True;TrustServerCertificate=False`, a certificate matching the SQL hostname, and separate runtime and migration secret files. The demo catalog and original Windows catalog are excluded by deployment procedures, and the latter is rejected by startup checks.

Run the production `migrate` service explicitly with `--profile operations run --rm migrate`; it will not start during normal startup. For first Admin provisioning, use the same one-shot service with the password mount, email, and `--operation=provision-admin` override. After confirming the migration, bring up the stack with `up -d --wait`.

Use the previous verified image digests for a code rollback if the migrated schema is backward compatible. For an incompatible migration, stop writers and restore the paired DB and file snapshot through the tested restore procedure. Practice restore in a new catalog first. Keep known-good image digests and backup identifiers in a release record. [Attachment backup and restore](attachments-and-backups.md)

## Health, security, and CI

`/health/live` checks that the process responds. `/health/ready` requires SQL connectivity, no pending migrations, writable private storage and a response from required ClamAV. Both return only status. Nginx logs IP, method, status and timing, with no path, query string, headers or body. Maintain the same query-token redaction on upstream appliances.

The ClamAV image runs its signature updater with persistent signature storage. Monitor update failures and signature age, and use an explicit clean-file and standard EICAR drill after scanner changes. Production upload rejects unavailable scanners and unknown responses. Review legacy attachments offline using a private read-only snapshot and a manifest containing attachment identifiers, hashes, scanner/signature versions and outcomes. Quarantine or other changes to live data require a separate authorized procedure.

GitHub Actions runs Windows-independent .NET and Chrome suites with temporary credentials and a disposable SQL Server container, plus image builds and a private Compose smoke test. The workflow uploads Cobertura data without browser sessions or test credentials. Image publication and production deployment require an approved registry, credentials and a target host. This repository does not publish or deploy on a push. Keep registry access scoped to a release identity and verify image provenance before assigning release digests.

The scanner/API namespace sharing and explicit proxy IP are intended for a single host. Multiple hosts require tested networking, shared storage strategy, coordinated load balancing and the SignalR considerations in [Security operations](security-and-testing.md). The localhost demo is not a production endpoint.
