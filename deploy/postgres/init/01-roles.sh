#!/bin/sh
# Rôles PostgreSQL de Joignable (spécifications §8) — exécuté une seule fois, à la création du volume.
#   joignable_migrator : propriétaire du schéma, utilisé uniquement par les migrations.
#   joignable_app      : utilisé par l’application, sans droit de modifier le schéma.
#                        Les migrations des journaux d’audit lui retirent UPDATE et DELETE.
set -eu

read_secret() {
  # $1 : fichier de secret Docker, $2 : variable de repli (développement)
  if [ -f "$1" ]; then cat "$1"; else eval "printf '%s' \"\${$2:-}\""; fi
}

MIGRATOR_PASSWORD="$(read_secret /run/secrets/db_migrator_password JOIGNABLE_MIGRATOR_PASSWORD)"
APP_PASSWORD="$(read_secret /run/secrets/db_app_password JOIGNABLE_APP_PASSWORD)"
# Facultatif : rôle de purge des journaux (JOI-044), sans aucun autre droit.
MAINTENANCE_PASSWORD="$(read_secret /run/secrets/db_maintenance_password JOIGNABLE_MAINTENANCE_PASSWORD)"

if [ -z "$MIGRATOR_PASSWORD" ] || [ -z "$APP_PASSWORD" ]; then
  echo "01-roles.sh : mots de passe des rôles absents" >&2
  exit 1
fi

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
  -v migrator_password="$MIGRATOR_PASSWORD" -v app_password="$APP_PASSWORD" <<'SQL'
CREATE ROLE joignable_migrator LOGIN PASSWORD :'migrator_password';
CREATE ROLE joignable_app LOGIN PASSWORD :'app_password';

REVOKE ALL ON DATABASE joignable FROM PUBLIC;
GRANT CONNECT, TEMPORARY ON DATABASE joignable TO joignable_migrator, joignable_app;

REVOKE CREATE ON SCHEMA public FROM PUBLIC;
ALTER SCHEMA public OWNER TO joignable_migrator;
GRANT USAGE ON SCHEMA public TO joignable_app;

-- Droits par défaut sur tout ce que créeront les migrations.
ALTER DEFAULT PRIVILEGES FOR ROLE joignable_migrator IN SCHEMA public
  GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO joignable_app;
ALTER DEFAULT PRIVILEGES FOR ROLE joignable_migrator IN SCHEMA public
  GRANT USAGE, SELECT ON SEQUENCES TO joignable_app;
SQL

if [ -n "$MAINTENANCE_PASSWORD" ]; then
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" -v maintenance_password="$MAINTENANCE_PASSWORD" <<'SQL'
CREATE ROLE joignable_maintenance LOGIN PASSWORD :'maintenance_password';
GRANT CONNECT ON DATABASE joignable TO joignable_maintenance;
GRANT USAGE ON SCHEMA public TO joignable_maintenance;
SQL
fi
