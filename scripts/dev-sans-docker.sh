#!/usr/bin/env bash
# Développement sans Docker : PostgreSQL installé sur la machine, serveur SMTP de capture local (MailHog ou
# Mailpit sur localhost:1025), application en rechargement automatique (dotnet watch).
#
#   scripts/dev-sans-docker.sh             # vérifie, prépare la base si besoin, lance l’application
#   scripts/dev-sans-docker.sh --setup     # prépare seulement la base (une fois)
#   scripts/dev-sans-docker.sh --invitation  # garder l’inscription sur invitation (comme le pilote)
#
# Variables : JOIGNABLE_DB_HOST (localhost), JOIGNABLE_DB_PORT (5432), JOIGNABLE_SMTP_PORT (1025).
# La base n’est jamais effacée par ce script. Voir docs/installation.md, « Sans Docker ».
set -euo pipefail
cd "$(dirname "$0")/.."

db_host="${JOIGNABLE_DB_HOST:-localhost}"
db_port="${JOIGNABLE_DB_PORT:-5432}"
smtp_port="${JOIGNABLE_SMTP_PORT:-1025}"
setup_only=0
registration_open=true
for arg in "$@"; do
  case "$arg" in
    --setup) setup_only=1 ;;
    --invitation) registration_open=false ;;
    -h|--help) sed -n '2,12p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "Option inconnue : $arg" >&2; exit 2 ;;
  esac
done

info() { printf '\n\033[1m==> %s\033[0m\n' "$*"; }
ok() { printf '  \033[32m✓\033[0m %s\n' "$*"; }
warn() { printf '  \033[33m!\033[0m %s\n' "$*"; }
fail() { printf '  \033[31m✗\033[0m %s\n' "$*" >&2; exit 1; }

port_open() { (exec 3<>"/dev/tcp/$1/$2") 2>/dev/null; }

# Commande psql en superutilisateur PostgreSQL (compte système « postgres », comme après « apt install postgresql »).
as_postgres() {
  if [ "$(id -un)" = "postgres" ]; then "$@"; elif [ "$(id -u)" = "0" ]; then su postgres -c "$(printf '%q ' "$@")"; else sudo -u postgres "$@"; fi
}

info "PostgreSQL ($db_host:$db_port)"
command -v dotnet >/dev/null || fail "SDK .NET 10 introuvable : voir docs/installation.md."
port_open "$db_host" "$db_port" || fail "PostgreSQL ne répond pas sur $db_host:$db_port. Installez-le (sudo apt install postgresql) ou démarrez-le (sudo service postgresql start)."
ok "PostgreSQL répond"

# Préparation idempotente : base « joignable » et rôles de l’application, avec le script de production.
if PGPASSWORD=dev-migrator psql -h "$db_host" -p "$db_port" -U joignable_migrator -d joignable -tAc 'select 1' >/dev/null 2>&1; then
  ok "Base « joignable » et rôles déjà prêts"
else
  info "Préparation de la base (mot de passe sudo possible)"
  if ! as_postgres psql -p "$db_port" -tAc "select 1 from pg_database where datname = 'joignable'" | grep -q 1; then
    as_postgres createdb -p "$db_port" joignable
    ok "Base « joignable » créée"
  fi

  if as_postgres psql -p "$db_port" -tAc "select 1 from pg_roles where rolname = 'joignable_migrator'" | grep -q 1; then
    fail "Le rôle joignable_migrator existe déjà avec un autre mot de passe : ALTER ROLE joignable_migrator PASSWORD 'dev-migrator'; (et joignable_app : 'dev-app')."
  fi

  # Le script est lu par votre compte et transmis sur l’entrée standard : le compte « postgres » n’a pas le
  # droit de lire votre dossier personnel.
  as_postgres env POSTGRES_USER=postgres POSTGRES_DB=joignable PGPORT="$db_port" \
    JOIGNABLE_MIGRATOR_PASSWORD=dev-migrator JOIGNABLE_APP_PASSWORD=dev-app JOIGNABLE_MAINTENANCE_PASSWORD=dev-maintenance \
    sh -s < deploy/postgres/init/01-roles.sh >/dev/null
  ok "Rôles joignable_migrator, joignable_app et joignable_maintenance créés (mots de passe de développement)"
fi

[ "$setup_only" -eq 1 ] && { ok "Base prête. Lancez scripts/dev-sans-docker.sh"; exit 0; }

# La chaîne de connexion passe par une variable d’environnement : elle l’emporte sur les secrets utilisateur
# éventuellement posés par install-dev.sh (port de la base Docker).
export ConnectionStrings__Joignable="Host=$db_host;Port=$db_port;Database=joignable;Username=joignable_migrator;Password=dev-migrator"
export ConnectionStrings__Maintenance="Host=$db_host;Port=$db_port;Database=joignable;Username=joignable_maintenance;Password=dev-maintenance"
export ASPNETCORE_ENVIRONMENT=Development
export Features__RegistrationOpen="$registration_open"

info "E-mails (localhost:$smtp_port)"
if port_open localhost "$smtp_port"; then
  export Smtp__Host=localhost Smtp__Port="$smtp_port" Smtp__Security=None
  ok "Serveur SMTP de capture trouvé (MailHog ou Mailpit) : boîte de réception sur http://localhost:8025"
else
  export Smtp__Host=
  warn "Rien n’écoute sur localhost:$smtp_port : les e-mails ne partent pas (une ligne « E-mail non envoyé » dans le journal)."
  warn "Lancez MailHog ou Mailpit pour les voir."
fi

info "Application : http://localhost:5080"
echo "  Connexion sans téléphone : http://localhost:5080/dev/whatsapp (ou scripts/simulate-whatsapp.sh)"
echo "  SMS simulés : /dev/sms · second facteur : /dev/otp · super administrateur : +237 650 000 001"
[ "$registration_open" = true ] && echo "  Inscription ouverte (pas de code d’invitation)."
exec dotnet watch --project src/Joignable.Web
