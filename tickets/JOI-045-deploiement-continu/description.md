# JOI-045 · Déploiement continu sur la recette et la production

| | |
| --- | --- |
| Statut | En cours |
| Jalon | M5 — Administration et durcissement |
| Dépend de | [JOI-004](../JOI-004-hebergement-domaine/) |
| Références | Spécifications techniques §11 (intégration continue, migrations, environnements) |

## Contexte

La CI construit déjà les images ; il reste à les déployer.

## Objectif

Déploiement automatique sur la recette depuis la branche principale, en production après validation manuelle.

## Périmètre

- Environnements GitHub `recette` et `production` (validation manuelle sur la production).
- Déploiement par SSH : `docker compose pull` des images GHCR puis `up -d --wait`.
- Retour arrière : redéployer l’image précédente (migrations rétrocompatibles).
- Page de maintenance pendant la bascule.

## Critères d’acceptation

- [ ] Une fusion sur `main` met à jour la recette sans intervention ; `/sante` est vérifié après déploiement.
