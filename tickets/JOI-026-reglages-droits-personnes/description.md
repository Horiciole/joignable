# JOI-026 · Réglages, suppression du profil et export des données

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M3 — Profil et relations |
| Dépend de | [JOI-020](../JOI-020-profil-titulaire/) |
| Références | Cahier des charges §4.5, §11 (droits de chacun)<br>Spécifications techniques §3 (route `/reglages`), §8 (droits des personnes) |

## Contexte

Chaque titulaire contrôle ses options et peut partir avec ses données.

## Objectif

Écran de réglages, suppression du profil et export JSON.

## Périmètre

- `/reglages` : afficher le prénom sur la page publique, adresse e-mail, déconnexion de tous les appareils.
- Export JSON à la demande : profil, proches (sans les numéros des proches), journal d’accès.
- Suppression : confirmation, suppression logique du profil et de ses relations, purge définitive après 30 jours (délai à valider, JOI-007), jetons publics révoqués immédiatement.

## Hors périmètre

- Réglage d’accès direct des urgences : phase 2, hors MVP.

## Critères d’acceptation

- [x] Après suppression, `/p/{ancien jeton}` répond comme un jeton inconnu.
