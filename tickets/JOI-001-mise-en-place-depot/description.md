# JOI-001 · Mise en place du dépôt et fondations techniques

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M1 — Fondations |
| Dépend de | — |
| Références | Spécifications techniques §1, §2, §3, §5, §8, §9, §10, §11<br>Spécifications techniques §12 (M1) |

## Contexte

Le dépôt était vide. Il fallait poser la structure de la solution, l’outillage, la sécurité de base et le déploiement avant d’écrire la moindre fonctionnalité.

## Objectif

Disposer d’une solution .NET 10 compilable, testée, déployable sur un serveur, avec la charte graphique en CSS et les briques de sécurité réutilisées par tous les tickets suivants.

## Périmètre

- Solution en couches : `Joignable.Domain`, `Joignable.Application`, `Joignable.Infrastructure`, `Joignable.Web` et trois projets de test.
- Gestion centralisée des versions de paquets, analyseurs avec avertissements bloquants.
- Service de décision d’accès (spécifications §7) et quotas, testés règle par règle.
- Chiffrement des champs, empreintes, générateur de codes, normalisation et masquage des numéros.
- Cookie de session, politiques d’autorisation, en-têtes de sécurité, limites de débit, `/sante`.
- Mise en page et composants de la charte graphique.
- Dockerfile, Docker Compose (dev et prod), Caddy, rôles PostgreSQL, secrets, sauvegarde.
- Scripts d’installation Ubuntu, intégration continue, documentation.

## Hors périmètre

- Tables métier (utilisateurs, profils, relations…) : tickets JOI-010 et suivants.
- Déploiement automatique : JOI-045.

## Critères d’acceptation

- [x] `dotnet build` sans avertissement, `dotnet test` vert (unitaires et intégration).
- [x] `/sante` répond `Healthy` en dev et derrière Caddy en prod.
- [x] Aucun style ni script en ligne ; contrôles axe-core sans violation à 360 et 1280 px.
- [x] `install-dev.sh` et `install-prod.sh` vont au bout sur Ubuntu 24.04.
