# Automated tests and security operations

## Run the suites

Use .NET 10 SDK, Node.js 24, Chrome and a SQL Server login with permission to create, back up and restore disposable databases. Prefer a dedicated development SQL instance. The credentials must never identify the application database as their initial catalog. The name of each test catalog starts with `ITSupport_Test_` and ends in a generated 32-character lowercase hexadecimal identifier.

The verified .NET 10 baseline is 39 unit, 14 SQL Server integration and 2 Chrome E2E tests, with no failures or skips. Local unit coverage was 5.27% line and 19.00% branch. Local integration coverage was 85.44% line and 45.49% branch. [Baseline CI and coverage artifact](https://github.com/beyzz6/IT-support-system/actions/runs/47406469062)

From the repository root on Windows, set `IT_SUPPORT_TEST_SQL_BASE` to an explicit SQL Server connection with integrated authentication or inject the equivalent connection from your secret store. A trusted SQL Server certificate is preferred:

```powershell
$env:IT_SUPPORT_TEST_SQL_BASE = 'Server=localhost;Integrated Security=True;Encrypt=True'
npm ci
npm --prefix frontend ci
./scripts/test-isolated.ps1
```

For a local self-signed development instance, use a trusted local certificate or follow the instance's existing client trust policy. Never change server encryption settings to make a test pass. The script requires an explicit test server, rejects an application catalog, generates a fresh test catalog and a temporary JWT key, and runs `dotnet test` with the Cobertura collector. It then runs the Chrome Playwright project against separate API and Vite ports. Playwright refuses preexisting servers on those ports. Pass `-SkipBrowser` when Chrome is unavailable and record that the browser suite was skipped. `dotnet test backend/tests/ITSupportAPI.UnitTests -c Release` runs the database-free unit subset.

`Testing` uses only `IT_SUPPORT_TEST_SQL` and `IT_SUPPORT_TEST_JWT`, checks the actual connected catalog before startup, disables scheduled workers, and stores test files at `<OS temp>/it-support-isolated-tests/<catalog>/.attachment-storage`. Test settings supplied to another environment are rejected. The cleanup worker test advances its actual timer with a controlled clock. Automated tests leave test catalogs, backups and local test storage intact. Coverage, test results and browser outputs are local artifacts. Do not publish them as source files.

## JWT startup, rotation and logout

Use a CSPRNG-generated Base64 key containing at least 32 random bytes. Set issuer and audience through configuration. Compose supplies a mounted secret through `Jwt__KeyFile`. Production also supports a deployment-provided `Jwt__Key` environment variable. Development may instead use the application's .NET User Secrets store. Source-controlled and local application JSON files do not supply the signing key. The app refuses to start with a missing or weak key.

For local development, use this from the repository root. The generated secret is passed over stdin and the tool's output is suppressed.

```powershell
$bytes = New-Object byte[] 48
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
@{ 'Jwt:Key' = [Convert]::ToBase64String($bytes) } | ConvertTo-Json -Compress |
    dotnet user-secrets set --project backend/ITSupportAPI/ITSupportAPI.csproj | Out-Null
```

For production rotation, provision a fresh secret in the deployment store, stop all instances or drain traffic, update all instances to the same new value, and restart. Verify that a fresh login works and old tokens return 401. The new key and the session-version migration invalidate existing tokens. A phased multi-key rollout is outside the current design. Treat previous exposed keys as compromised, rotate them and check access logs without revealing token or secret values. Do not rewrite Git history as part of a deployment.

The normal **Sign out** removes the token in the current browser profile. A copied JWT remains usable until it expires or the account session version changes. Authenticated `POST /api/Auth/revoke-sessions` invalidates all of that account's tokens. `POST /api/Auth/password` verifies the current password, saves the new password and rotates the same account's session version. A real Admin role change rotates it too. Reverting a role does not restore an old version. Version checks are made against SQL Server for authenticated requests. Check the affected account by signing in again after successful revocation.

## SignalR and API deployment

Socket addresses include the account's session version. New connections with invalid or expired tokens are rejected. Connections automatically close at token expiry. Version changes send a best-effort signal to clear the current frontend session, and new notifications target the current version. An obsolete socket that misses the signal may remain connected until expiry. It has no callable application hub methods, receives no new current-version refresh signals and cannot retrieve private content over REST. Overlapping in-flight activity may send a refresh hint to the previous address. The hint carries no private data, and REST checks the current session and access scope independently.

On one server the invalidation signal is delivered within that hub instance. Across servers, SQL version validation and versioned addresses still apply on every instance. Prompt delivery between instances requires a supported SignalR backplane or managed SignalR. Configure appropriate affinity where the selected transport requires it. Rate limits are per process and keyed by the observed client IP, or the proxy address if the app does not have a trusted forwarded-header configuration. Apply a gateway policy for a distributed quota.

Set `Cors__AllowedOrigins__0` and additional indexed values to exact HTTPS frontend origins in production. Proxy deployments must configure trusted forwarding and TLS consistently. The app uses HSTS and rejects insecure production traffic. Swagger is exposed only in Development. The app strips the Hub's `access_token` query parameter before application authentication and later middleware, and suppresses routine hosting and connection diagnostic logging. Reverse proxies, ingress, APM and load balancers may see the original URL. Remove query strings or redact `access_token` and Authorization before forwarding logs. Never enable logging of credentials, request bodies or JWT payloads.

See [Attachments and coordinated backups](attachments-and-backups.md) for scanner setup, storage permissions and restore drills.
