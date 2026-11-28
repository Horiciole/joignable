#!/usr/bin/env bash
# Déploiement d’une version sur le serveur (JOI-045), lancé par GitHub Actions par SSH ou à la main.
#
#   scripts/deploy.sh <sha>        # images ghcr.io/<dépôt>:<sha> et ghcr.io/<dépôt>-migrator:<sha>
#   scripts/deploy.sh --rollback   # retour à la version précédente (migrations rétrocompatibles)
#
# Pendant la bascule, Caddy sert la page de maintenance (deploy/maintenance). Après le démarrage, /sante est
# vérifié ; en cas d’échec, retour automatique à la version précédente.
set -euo pipefail
cd "$(dirname "$0")/.."

: "${JOIGNABLE_REGISTRY:=ghcr.io/horiciole/joignable}"
history_file=".deployed-versions"
touch "$history_file"

# Secret ajouté après l’installation (fournisseur SMS) : créé vide pour que Docker Compose démarre.
if [ ! -e deploy/secrets/sms_secret ]; then
  : > deploy/secrets/sms_secret
  chmod 644 deploy/secrets/sms_secret
  echo "Secret créé (vide) : deploy/secrets/sms_secret"
fi

if [ "${1:-}" = "--rollback" ]; then
  version="$(tail -n 2 "$history_file" | head -n 1)"
  [ -n "$version" ] || { echo "Aucune version précédente connue." >&2; exit 1; }
  echo "Retour à la version $version"
else
  version="${1:?usage : scripts/deploy.sh <sha> | --rollback}"
fi

case "$version" in
  *[!0-9a-zA-Z._-]*) echo "Version invalide : $version" >&2; exit 2 ;;
esac

domain="$(grep '^JOIGNABLE_DOMAIN=' .env | cut -d= -f2-)"
previous="$(tail -n 1 "$history_file" || true)"

run() {
  export JOIGNABLE_IMAGE="$JOIGNABLE_REGISTRY:$1"
  export JOIGNABLE_MIGRATOR_IMAGE="$JOIGNABLE_REGISTRY-migrator:$1"
  docker compose pull app migrate
  # La tâche de migration passe avant l’application (depends_on) ; --wait attend que tout soit sain.
  docker compose up -d --wait --remove-orphans
}

healthy() {
  for _ in $(seq 1 30); do
    curl -fsS "https://$domain/sante" >/dev/null 2>&1 && return 0
    sleep 2
  done
  return 1
}

run "$version"
if healthy; then
  [ "${1:-}" = "--rollback" ] && sed -i '$ d' "$history_file" || echo "$version" >> "$history_file"
  echo "Version $version en ligne, /sante répond."
  exit 0
fi

echo "La version $version ne répond pas sur /sante." >&2
if [ -n "$previous" ] && [ "$previous" != "$version" ]; then
  echo "Retour automatique à $previous." >&2
  run "$previous"
  healthy && echo "Version $previous rétablie." >&2
fi
exit 1
