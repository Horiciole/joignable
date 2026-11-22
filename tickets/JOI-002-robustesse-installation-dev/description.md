# JOI-002 · Robustesse du script d’installation de développement

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M1 — Fondations |
| Dépend de | [JOI-001](../JOI-001-mise-en-place-depot/) |
| Références | docs/installation.md §1 et §3 |

## Contexte

Premier lancement de `install-dev.sh` sur le poste du porteur (Ubuntu 24.04) : quatre blocages successifs, aucun lié au code de Joignable.

## Objectif

Que `install-dev.sh` aille au bout sur un poste de développement réel, déjà chargé d’autres outils.

## Périmètre

- Dépôts apt tiers en erreur (PPA modifié, clé GPG manquante) : le script s’arrêtait sans message.
- Lancement avec `sudo` : les fichiers de compilation et le cache NuGet auraient appartenu à root.
- Port 5432 déjà occupé par un PostgreSQL local.
- Limite inotify (128 instances) atteinte par `dotnet watch`.

## Critères d’acceptation

- [x] Un dépôt apt cassé produit un avertissement, pas un arrêt.
- [x] `sudo ./scripts/install-dev.sh` s’arrête avec un message explicite.
- [x] Avec 5432 occupé, la base démarre sur un autre port et l’application s’y connecte.
- [x] `dotnet watch` démarre après le script, même en partant d’une limite inotify à 128.
