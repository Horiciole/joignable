# JOI-044 · Rétention, purges et intégrité des journaux

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M5 — Administration et durcissement |
| Dépend de | [JOI-035](../JOI-035-journal-acces-chaine/), [JOI-030](../JOI-030-verification-identite/), [JOI-007](../JOI-007-validation-juridique/) |
| Références | Spécifications techniques §8 (journaux d’audit, pièces d’identité), §10 (tâches de fond) |

## Contexte

Les données ne sont gardées que le temps nécessaire, et la chaîne du journal doit être vérifiable hors de la base.

## Objectif

Mettre en place les tâches de rétention et de contrôle.

## Périmètre

- Purge quotidienne des pièces d’identité arrivées à `RetainUntil`.
- Purge mensuelle des journaux de plus de 12 mois (durée à valider) par un rôle de maintenance dédié, avec point de contrôle de la chaîne.
- Purge définitive des profils supprimés depuis 30 jours.
- Vérification hebdomadaire de toute la chaîne `AccessLog` et `AdminAuditLog`, alerte en cas de rupture.
- Ancrage quotidien : dernière empreinte envoyée par e-mail au super administrateur.

## Critères d’acceptation

- [ ] Une ligne modifiée à la main en base est détectée par la vérification hebdomadaire (test).
