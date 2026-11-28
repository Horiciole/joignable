#!/usr/bin/env bash
# Restauration complète sur une machine vierge (JOI-046), chronométrée.
#
#   scripts/restore.sh <base.dump.age> [<pieces.tar.age>] <clé privée age>
#
# Prérequis : scripts/install-prod.sh déjà passé (Docker, .env, deploy/secrets/ restaurés depuis le coffre :
# sans les mêmes clés Crypto__*, les données chiffrées sont illisibles).
set -euo pipefail
cd "$(dirname "$0")/.."

if [ $# -lt 2 ]; then
  sed -n '2,8p' "$0" | sed 's/^# \{0,1\}//'
  exit 2
fi

dump="$1"
if [ $# -eq 3 ]; then ids="$2"; key="$3"; else ids=""; key="$2"; fi
start=$(date +%s)

docker compose up -d --wait db
echo "Base : restauration de $dump"
age -d -i "$key" "$dump" | docker compose exec -T db pg_restore -U postgres -d joignable --clean --if-exists --no-owner --role=joignable_migrator

if [ -n "$ids" ]; then
  echo "Pièces d’identité : restauration de $ids"
  docker volume create joignable_identity-data >/dev/null
  age -d -i "$key" "$ids" | docker run --rm -i -v joignable_identity-data:/data alpine:3.20 tar -C /data -xf -
fi

docker compose up -d --wait
domain="$(grep '^JOIGNABLE_DOMAIN=' .env | cut -d= -f2-)"
curl -fsS "https://$domain/sante" && echo
echo "Restauration terminée en $(( $(date +%s) - start )) secondes."
