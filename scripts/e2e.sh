#!/usr/bin/env bash
# Test de bout en bout (Playwright) contre une application lancée en Development, tous services simulés :
# WhatsApp (webhook signé), SMS (/dev/sms), e-mails (Mailpit), second facteur (/dev/otp).
#
#   scripts/e2e.sh                  # démarre PostgreSQL et Mailpit, l’application, lance les tests, arrête l’application
#   scripts/e2e.sh --filter EndToEnd
#
# Variables : JOIGNABLE_E2E_CHROMIUM (chemin d’un Chromium déjà installé), JOIGNABLE_E2E_PORT (5080).
set -euo pipefail
cd "$(dirname "$0")/.."

port="${JOIGNABLE_E2E_PORT:-5080}"
url="http://localhost:${port}"
log="$(mktemp -t joignable-e2e.XXXXXX.log)"

env_file=()
[ -f .env.dev ] && env_file=(--env-file .env.dev)
docker compose "${env_file[@]}" -f compose.dev.yaml up -d --wait

dotnet build --nologo -v quiet
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS="$url" \
  Features__RegistrationOpen=true Features__RequesterSignupOpen=true Features__SmsFallbackEnabled=true \
  Admin__RequireSecondFactor=true \
  dotnet run --no-build --no-launch-profile --project src/Joignable.Web >"$log" 2>&1 &
app=$!
trap 'kill $app 2>/dev/null || true' EXIT

for _ in $(seq 1 60); do
  curl -fs "$url/sante" >/dev/null 2>&1 && break
  sleep 1
done
curl -fs "$url/sante" >/dev/null || { echo "L’application n’a pas démarré, voir $log" >&2; exit 1; }

filter=()
[ "${1:-}" = "--filter" ] && filter=(--filter "$2")
JOIGNABLE_E2E_BASE_URL="$url" dotnet test tests/Joignable.E2E --no-build "${filter[@]}"
echo "Journal de l’application : $log"
