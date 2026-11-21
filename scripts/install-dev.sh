#!/usr/bin/env bash
# Installation d’un poste de développement Joignable sur Ubuntu.
#
#   ./scripts/install-dev.sh            # SDK .NET, Docker, outils, base PostgreSQL locale
#   ./scripts/install-dev.sh --e2e      # + navigateur Chromium pour les tests Playwright
#   ./scripts/install-dev.sh --no-db    # sans démarrer PostgreSQL
#
# Le script est idempotent : on peut le relancer sans risque.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# shellcheck source=scripts/lib.sh
. "$ROOT/scripts/lib.sh"

WITH_E2E=0
WITH_DB=1
for arg in "$@"; do
  case "$arg" in
    --e2e) WITH_E2E=1 ;;
    --no-db) WITH_DB=0 ;;
    -h|--help) sed -n '2,9p' "$0"; exit 0 ;;
    *) fail "Option inconnue : $arg" ;;
  esac
done

cd "$ROOT"
refuse_sudo
require_ubuntu
install_base_packages
install_dotnet
install_docker
add_user_to_docker_group

info "Outils .NET du dépôt (dotnet-ef…) et dépendances NuGet"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet tool restore
dotnet restore Joignable.sln
ok "Dépendances restaurées"

if [ "$WITH_E2E" -eq 1 ]; then
  info "Navigateur pour les tests de parcours (Playwright)"
  dotnet build tests/Joignable.E2E -v q
  # Le script playwright.ps1 est fourni par le paquet Microsoft.Playwright ; PowerShell est un outil local du dépôt.
  if [ "$(id -u)" -eq 0 ]; then
    dotnet tool run pwsh tests/Joignable.E2E/bin/Debug/net10.0/playwright.ps1 install --with-deps chromium
  else
    dotnet tool run pwsh tests/Joignable.E2E/bin/Debug/net10.0/playwright.ps1 install-deps chromium 2>/dev/null \
      || sudo "$(command -v dotnet)" tool run pwsh tests/Joignable.E2E/bin/Debug/net10.0/playwright.ps1 install-deps chromium
    dotnet tool run pwsh tests/Joignable.E2E/bin/Debug/net10.0/playwright.ps1 install chromium
  fi
  ok "Chromium installé pour Playwright"
fi

if [ "$WITH_DB" -eq 1 ]; then
  info "Base PostgreSQL de développement (compose.dev.yaml)"
  docker_cmd compose -f compose.dev.yaml up -d --wait
  ok "PostgreSQL écoute sur 127.0.0.1:5432"
fi

info "Compilation et tests unitaires"
dotnet build Joignable.sln -v q
dotnet test tests/Joignable.Domain.Tests -v q --nologo
ok "Poste de développement prêt"

cat <<'TXT'

Étapes suivantes :
  dotnet watch --project src/Joignable.Web     # http://localhost:5080 (migrations appliquées au démarrage)
  dotnet test                                  # tests unitaires et d’intégration (Docker requis)
  http://localhost:5080/dev/composants         # vitrine des composants de la charte

Documentation : docs/installation.md
TXT
