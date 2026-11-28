#!/usr/bin/env bash
# Sauvegarde chiffrée de la base Joignable (spécifications §11).
# Chiffrée avec age avant d’être écrite ; 7 quotidiennes et 4 hebdomadaires conservées.
# La copie hors du serveur (autre prestataire) se branche à la fin, selon l’hébergeur choisi.
set -euo pipefail
umask 077

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
set -a
# shellcheck disable=SC1091
. ./.env
set +a

: "${BACKUP_AGE_RECIPIENT:?BACKUP_AGE_RECIPIENT doit contenir une clé publique age}"
BACKUP_DIR="${BACKUP_DIR:-/var/backups/joignable}"
install -d -m 700 "$BACKUP_DIR/daily" "$BACKUP_DIR/weekly"

stamp="$(date -u +%Y%m%dT%H%M%SZ)"
file="$BACKUP_DIR/daily/joignable-$stamp.dump.age"

docker compose exec -T db pg_dump -U postgres -d joignable --format=custom \
  | age -r "$BACKUP_AGE_RECIPIENT" > "$file.tmp"
mv "$file.tmp" "$file"
echo "Sauvegarde écrite : $file"

# Pièces d’identité (JOI-046) : déjà chiffrées par l’application, archivées et chiffrées une seconde fois.
ids="$BACKUP_DIR/daily/joignable-identity-$stamp.tar.age"
if docker volume inspect joignable_identity-data >/dev/null 2>&1; then
  docker run --rm -v joignable_identity-data:/data:ro alpine:3.20 tar -C /data -cf - . \
    | age -r "$BACKUP_AGE_RECIPIENT" > "$ids.tmp"
  mv "$ids.tmp" "$ids"
  echo "Pièces d’identité : $ids"
fi

# Le dimanche, une copie hebdomadaire.
if [ "$(date -u +%u)" = "7" ]; then
  cp "$file" "$BACKUP_DIR/weekly/"
  [ -f "$ids" ] && cp "$ids" "$BACKUP_DIR/weekly/"
fi

# Rotation (noms de fichiers produits par ce script, sans caractères spéciaux).
# shellcheck disable=SC2012
ls -1t "$BACKUP_DIR"/daily/*.age 2>/dev/null | tail -n +8 | xargs -r rm -f
# shellcheck disable=SC2012
ls -1t "$BACKUP_DIR"/weekly/*.age 2>/dev/null | tail -n +5 | xargs -r rm -f

# Copie hors du serveur, chez un autre prestataire (JOI-046) : un « remote » rclone configuré sur le serveur
# (rclone config), par exemple un stockage objet compatible S3. Les fichiers sont déjà chiffrés.
if [ -n "${BACKUP_RCLONE_REMOTE:-}" ]; then
  rclone copy "$BACKUP_DIR" "$BACKUP_RCLONE_REMOTE" --include "*.age" --max-age 8d
  echo "Copie hors du serveur : $BACKUP_RCLONE_REMOTE"
else
  echo "ATTENTION : BACKUP_RCLONE_REMOTE est vide, aucune copie hors du serveur." >&2
fi
