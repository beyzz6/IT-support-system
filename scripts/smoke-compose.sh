#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

scratch="$(mktemp -d)"
chmod 700 "$scratch"
export ACCEPT_EULA=Y
export JWT_KEY_FILE="$scratch/jwt"
export SQL_PASSWORD_FILE="$scratch/sa"
export SQL_CONNECTION_FILE="$scratch/connection"
export COMPOSE_PROJECT_NAME="itsupport-smoke-$(openssl rand -hex 6)"
url=http://127.0.0.1:8080
sql_password="Aa1!$(openssl rand -hex 24)"
account_password="Bb2!$(openssl rand -hex 24)"
if [[ "${GITHUB_ACTIONS:-}" == true ]]; then
  printf '::add-mask::%s\n' "$sql_password" "$account_password"
fi
openssl rand -base64 48 > "$JWT_KEY_FILE"
printf '%s' "$sql_password" > "$SQL_PASSWORD_FILE"
printf 'Server=sql;Database=ITSupport_Docker;User ID=sa;Password=%s;Encrypt=True;TrustServerCertificate=True' "$sql_password" > "$SQL_CONNECTION_FILE"
printf '%s' "$account_password" > "$scratch/admin"
chmod 444 "$JWT_KEY_FILE" "$SQL_PASSWORD_FILE" "$SQL_CONNECTION_FILE" "$scratch/admin"
phase='Compose startup'
trap 'result=$?; if (( result != 0 )); then printf "Compose smoke failed during %s.\n" "$phase" >&2; fi; docker compose stop >/dev/null 2>&1 || true' EXIT

docker compose config --quiet
docker compose up --build --wait --wait-timeout 420
if docker compose run --rm --no-deps --env Jwt__KeyFile=/run/secrets/missing migrate >"$scratch/missing-key" 2>&1; then
  echo 'Migration host unexpectedly accepted a missing signing key.' >&2
  exit 1
fi
grep -q 'A deployment secret file could not be read' "$scratch/missing-key"
docker compose run --rm --no-deps --volume "$scratch/admin:/run/bootstrap/admin-password:ro" \
  --env Deployment__AdminPasswordFile=/run/bootstrap/admin-password \
  --env Deployment__AdminEmail=admin@example.invalid migrate --operation=provision-admin

api() { curl --silent --show-error --fail-with-body --max-time 45 "$@"; }
login() {
  local token
  token="$(jq -cn --arg email "$1" --arg password "$account_password" '{email:$email,password:$password}' |
    api -H 'Content-Type: application/json' --data-binary @- "$url/api/Auth/login" | jq -er '.token')"
  if [[ "${GITHUB_ACTIONS:-}" == true ]]; then printf '::add-mask::%s\n' "$token" >&2; fi
  printf '%s' "$token"
}
register() {
  jq -cn --arg email "$1" --arg password "$account_password" '{email:$email,password:$password,fullName:"Synthetic account"}' |
    api -H 'Content-Type: application/json' --data-binary @- "$url/api/Auth/register"
}
expect_status() {
  local expected="$1"
  shift
  local status
  status="$(curl --silent --show-error --max-time 45 -o "$scratch/response" -w '%{http_code}' "$@")"
  if [[ "$status" != "$expected" ]]; then printf 'Expected status %s, received %s.\n' "$expected" "$status" >&2; exit 1; fi
}

phase='HTTP ingress and health'
api "$url/health/live" | grep -qx Healthy
api "$url/health/ready" | grep -qx Healthy
api "$url/incidents" | grep -q 'id="root"'

phase='accounts, ticket access and SignalR negotiation'
admin="$(login admin@example.invalid)"
employee_id="$(register employee@example.invalid | jq -er '.user.id')"
technician_id="$(register tech@example.invalid | jq -er '.user.id')"
[[ "$employee_id" =~ ^[0-9]+$ && "$technician_id" =~ ^[0-9]+$ ]]
api -X PUT -H "Authorization: Bearer $admin" -H 'Content-Type: application/json' \
  --data '{"role":"Technician"}' "$url/api/User/$technician_id/role" >/dev/null
employee="$(login employee@example.invalid)"
technician="$(login tech@example.invalid)"
expect_status 403 -H "Authorization: Bearer $employee" "$url/api/User"
expect_status 403 -H "Authorization: Bearer $technician" "$url/api/User"
ticket="$(api -H "Authorization: Bearer $employee" -H 'Content-Type: application/json' \
  --data '{"title":"İstanbul bağlantı sorunu","description":"Synthetic container smoke","priority":"P1 - Critical"}' \
  "$url/api/Incident" | jq -er '.id')"
[[ "$ticket" =~ ^[0-9]+$ ]]
expect_status 403 -H "Authorization: Bearer $technician" "$url/api/Incident/$ticket"
SMOKE_URL="$url" SMOKE_ADMIN="$admin" SMOKE_RECIPIENT="$employee" SMOKE_TICKET="$ticket" \
  SMOKE_TECHNICIAN="$technician_id" node scripts/check-notification-websocket.mjs

phase='ClamAV upload checks'
printf 'Synthetic clean attachment' > "$scratch/clean.txt"
file_id="$(api -H "Authorization: Bearer $employee" -F "file=@$scratch/clean.txt;type=text/plain" \
  "$url/api/Incident/$ticket/attachments" | jq -er '.id')"
[[ "$file_id" =~ ^[0-9]+$ ]]
printf '%s' 'X5O!P%@AP[4\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*' > "$scratch/eicar.txt"
expect_status 400 -H "Authorization: Bearer $employee" -F "file=@$scratch/eicar.txt;type=text/plain" "$url/api/Incident/$ticket/attachments"
jq -e '.message | contains("security scanner")' "$scratch/response" >/dev/null
api -H "Authorization: Bearer $employee" "$url/api/Incident/$ticket/attachments" | jq -e 'length == 1' >/dev/null

# A separate API process shares the private network but points to an unavailable loopback scanner.
SMOKE_TOKEN="$employee" SMOKE_TICKET="$ticket" docker compose run --rm --no-deps \
  --env SMOKE_TOKEN --env SMOKE_TICKET --env ASPNETCORE_HTTP_PORTS=8081 \
  --env Attachments__ClamAvPort=3311 --entrypoint /bin/sh api -ec '
    dotnet ITSupportAPI.dll >/tmp/scanner-unavailable.log 2>&1 &
    pid=$!
    trap "kill $pid 2>/dev/null || true" EXIT
    ready=false
    for n in $(seq 1 30); do
      if curl --silent --fail http://127.0.0.1:8081/health/live >/dev/null; then ready=true; break; fi
      sleep 1
    done
    test "$ready" = true
    test "$(curl --silent -o /dev/null -w "%{http_code}" http://127.0.0.1:8081/health/ready)" = 503
    printf "Synthetic unavailable scanner test" >/tmp/fail-closed.txt
    test "$(curl --silent -o /dev/null -w "%{http_code}" -H "Authorization: Bearer $SMOKE_TOKEN" \
      -F "file=@/tmp/fail-closed.txt;type=text/plain" "http://127.0.0.1:8081/api/Incident/$SMOKE_TICKET/attachments")" = 503
  '
api -H "Authorization: Bearer $employee" "$url/api/Incident/$ticket/attachments" | jq -e 'length == 1' >/dev/null

phase='report export'
docker compose exec -T api /bin/sh -ec \
  'test "$(find /data/attachments/.attachment-storage -type f | wc -l)" -eq 1'
docker compose exec -T sql /bin/bash -ec '
  export SQLCMDPASSWORD="$(cat /run/secrets/sql_password)"
  exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -d ITSupport_Docker -Q "$1"
' -- "IF (SELECT COUNT(*) FROM TicketHistories WHERE TicketId = $ticket AND Action LIKE N'Attachment uploaded:%') <> 1
       OR (SELECT COUNT(*) FROM TicketAttachments WHERE TicketId = $ticket) <> 1
       THROW 50001, 'Unexpected rejected-upload persistence.', 1;"
for format in excel pdf; do
  api -H "Authorization: Bearer $admin" "$url/api/Reports/export/$format?type=incidents" -o "$scratch/report.$format"
done
head -c 2 "$scratch/report.excel" | grep -qx PK
head -c 5 "$scratch/report.pdf" | grep -qx '%PDF-'
pdftotext -enc UTF-8 "$scratch/report.pdf" "$scratch/report.txt"
grep -Fq 'İstanbul bağlantı sorunu' "$scratch/report.txt"

phase='restart and persistence'
docker compose restart sql api >/dev/null
ready=false
for _ in {1..40}; do
  if curl --silent --fail --max-time 7 "$url/health/ready" | grep -qx Healthy; then ready=true; break; fi
  sleep 3
done
[[ "$ready" == true ]] || { echo 'Stack did not recover after restart.' >&2; exit 1; }
api -H "Authorization: Bearer $employee" "$url/api/Incident/$ticket/attachments/$file_id/download" -o "$scratch/download"
cmp "$scratch/clean.txt" "$scratch/download"
echo 'Compose smoke passed: migration, health, SPA, role scope, negotiation, ClamAV, reports, and restart persistence.'
