#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

name="itsupport-ci-sql-$(openssl rand -hex 8)"
catalog="ITSupport_Test_$(openssl rand -hex 16)"
export MSSQL_SA_PASSWORD="Aa1!$(openssl rand -hex 24)"
export IT_SUPPORT_TEST_JWT="$(openssl rand -base64 48)"
if [[ "${GITHUB_ACTIONS:-}" == true ]]; then
  printf '::add-mask::%s\n' "$MSSQL_SA_PASSWORD" "$IT_SUPPORT_TEST_JWT"
fi
export IT_SUPPORT_TEST_RUN=1

container_id=''
trap 'if [[ -n "$container_id" ]]; then docker container stop "$container_id" >/dev/null || true; fi' EXIT
container_id="$(docker run --detach --name "$name" --env ACCEPT_EULA=Y --env MSSQL_PID=Developer \
  --env MSSQL_SA_PASSWORD --publish 127.0.0.1::1433 mcr.microsoft.com/mssql/server:2022-latest)"
port="$(docker port "$container_id" 1433/tcp | sed -n 's/^127\.0\.0\.1://p')"
[[ "$port" =~ ^[0-9]+$ ]]
export IT_SUPPORT_TEST_SQL="Server=127.0.0.1,$port;Database=$catalog;User ID=sa;Password=$MSSQL_SA_PASSWORD;Encrypt=True;TrustServerCertificate=True"

ready=false
for _ in {1..60}; do
  if docker exec --env SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" "$container_id" /opt/mssql-tools18/bin/sqlcmd \
      -S localhost -U sa -C -b -Q 'SET NOCOUNT ON; SELECT 1' >/dev/null 2>&1; then
    ready=true
    break
  fi
  sleep 3
done
[[ "$ready" == true ]] || { echo 'Isolated SQL did not become ready.' >&2; exit 1; }

dotnet test backend/tests/ITSupportAPI.IntegrationTests -c Release --no-build \
  --collect 'XPlat Code Coverage' --results-directory backend/tests/TestResults/integration
npm --prefix frontend run test:e2e
