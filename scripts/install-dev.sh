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

# Vrai si personne n’écoute sur ce port TCP local (test de connexion, sans dépendre de ss ou netstat).
port_free() {
  ! timeout 1 bash -c "exec 3<>/dev/tcp/127.0.0.1/$1" 2>/dev/null
}

# dotnet watch et ASP.NET ouvrent plusieurs surveillances de fichiers (inotify) ; la limite
# Ubuntu par défaut (128 instances) est vite atteinte avec un éditeur ouvert.
raise_inotify_limits() {
  info "Limites de surveillance de fichiers (dotnet watch)"
  local instances watches
  instances="$(cat /proc/sys/fs/inotify/max_user_instances 2>/dev/null || echo 0)"
  watches="$(cat /proc/sys/fs/inotify/max_user_watches 2>/dev/null || echo 0)"
  if [ "$instances" -ge 1024 ] && [ "$watches" -ge 524288 ]; then
    ok "Déjà suffisantes (${instances} instances, ${watches} surveillances)"
    return
  fi
  [ "$instances" -lt 1024 ] && instances=1024
  [ "$watches" -lt 524288 ] && watches=524288
  printf '# Joignable : dotnet watch et les éditeurs surveillent beaucoup de fichiers.\nfs.inotify.max_user_instances = %s\nfs.inotify.max_user_watches = %s\n' \
    "$instances" "$watches" | as_root tee /etc/sysctl.d/60-joignable-inotify.conf >/dev/null
  if as_root sysctl -q -p /etc/sysctl.d/60-joignable-inotify.conf 2>/dev/null; then
    ok "Relevées à ${instances} instances et ${watches} surveillances (/etc/sysctl.d/60-joignable-inotify.conf)"
  else
    warn "Réglage écrit mais non appliqué (conteneur ?) ; il prendra effet au prochain démarrage."
  fi
}

# Port local de la base de dev, par ordre de préférence :
#  1. celui du conteneur déjà démarré ; 2. JOIGNABLE_DB_PORT ; 3. celui gardé dans .env.dev ;
#  4. 5432, ou le premier port libre de 5433 à 5450 (un PostgreSQL local occupe souvent 5432).
choose_db_port() {
  local port saved
  port="$( { docker_cmd compose -f compose.dev.yaml port db 5432 | sed -n 's/.*:\([0-9]*\)$/\1/p' | head -1; } 2>/dev/null || true)"
  if [ -n "$port" ]; then echo "$port"; return; fi

  if [ -n "${JOIGNABLE_DB_PORT:-}" ]; then
    port_free "$JOIGNABLE_DB_PORT" || fail "Le port ${JOIGNABLE_DB_PORT} (JOIGNABLE_DB_PORT) est déjà utilisé."
    echo "$JOIGNABLE_DB_PORT"; return
  fi

  saved="$(sed -n 's/^JOIGNABLE_DB_PORT=//p' .env.dev 2>/dev/null || true)"
  if [ -n "$saved" ] && port_free "$saved"; then echo "$saved"; return; fi

  for port in 5432 $(seq 5433 5450); do
    if port_free "$port"; then
      [ "$port" != 5432 ] && warn "Le port 5432 est déjà pris (PostgreSQL local ?) : la base de dev utilisera ${port}."
      echo "$port"; return
    fi
  done
  fail "Aucun port libre entre 5432 et 5450 pour la base de développement."
}

cd "$ROOT"
refuse_sudo
require_ubuntu
install_base_packages
install_dotnet
install_docker
add_user_to_docker_group
raise_inotify_limits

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
  info "Base PostgreSQL et capture des e-mails de développement (compose.dev.yaml)"
  DB_PORT="$(choose_db_port)"
  printf 'JOIGNABLE_DB_PORT=%s\n' "$DB_PORT" > .env.dev
  docker_cmd compose --env-file .env.dev -f compose.dev.yaml up -d --wait
  ok "PostgreSQL écoute sur 127.0.0.1:${DB_PORT} (port gardé dans .env.dev)"
  ok "Mailpit capture les e-mails : http://localhost:8025"

  # La chaîne de connexion suit le port choisi, via les secrets utilisateur .NET
  # (hors du dépôt, lus automatiquement en développement).
  dotnet user-secrets set "ConnectionStrings:Joignable" \
    "Host=localhost;Port=${DB_PORT};Database=joignable;Username=joignable_migrator;Password=dev-migrator" \
    --project src/Joignable.Web >/dev/null
  ok "Application configurée pour ce port (dotnet user-secrets)"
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
