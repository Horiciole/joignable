# JOI-004 · Hébergeur, serveur et nom de domaine

| | |
| --- | --- |
| Statut | À décider |
| Jalon | M0 — Cadrage |
| Dépend de | [JOI-007](../JOI-007-validation-juridique/) |
| Références | Spécifications techniques §2, §11, §12 (question ouverte : hébergeur et région) |

## Contexte

La pile tourne sur un seul serveur Linux avec Docker Compose. Il faut choisir où, en tenant compte de la latence depuis Yaoundé et de la résidence des données.

## Objectif

Un serveur de recette et un serveur de production (ou un seul au départ) installés avec `install-prod.sh`, servis sur `joignable.net`.

## Périmètre

- Comparer deux ou trois hébergeurs : latence depuis Yaoundé, prix, sauvegardes, localisation des données.
- Faire valider la localisation par le juriste (transferts hors du pays).
- Réserver ou configurer le domaine `joignable.net` : enregistrements A/AAAA, sous-domaine de recette.
- Installer la recette avec `scripts/install-prod.sh`.

## Hors périmètre

- Déploiement automatique : JOI-045.

## Critères d’acceptation

- [ ] `https://recette.joignable.net/sante` (ou équivalent) répond `Healthy`.
- [ ] Le choix d’hébergeur et sa justification sont consignés dans `decisions.md`.
