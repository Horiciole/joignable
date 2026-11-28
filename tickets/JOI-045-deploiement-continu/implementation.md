# Implémentation

## Ce qui a été fait

- `scripts/deploy.sh <sha>` (sur le serveur) : images GHCR de l’application et de la migration pour ce commit, migration puis redémarrage (`docker compose up -d --wait`), vérification de `https://<domaine>/sante` ; échec → retour automatique à la version précédente. `scripts/deploy.sh --rollback` : retour manuel. Historique dans `.deployed-versions`. Caddy sert la page de maintenance pendant la bascule.
- `.github/workflows/deploy.yml` : après une CI verte sur `main`, déploiement de la **recette** par SSH ; la **production** suit dans l’environnement GitHub `production` (relecteurs obligatoires) ; déclenchement manuel possible avec un SHA. Secrets par environnement : `DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_SSH_KEY`, `DEPLOY_KNOWN_HOSTS` ; variable `DEPLOY_PATH`.
- La CI publie déjà les images `ghcr.io/<dépôt>:<sha>` et `-migrator:<sha>` (job `docker`) ; le job E2E passe par `scripts/e2e.sh`.

## Comment c’est vérifié

- `shellcheck` sans remarque ; YAML des workflows valide. Le déploiement réel attend le serveur (JOI-004).
