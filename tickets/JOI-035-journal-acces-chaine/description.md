# JOI-035 · Journal d’accès en ajout seul, chaîné

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M4 — Demande d’accès |
| Dépend de | [JOI-010](../JOI-010-modele-donnees-socle/) |
| Références | Cahier des charges §8 (contenu du journal, règles)<br>Spécifications techniques §4 (AccessLog, AdminAuditLog), §8 (journaux d’audit à écriture seule) |

## Contexte

La trace de chaque accès rend un recours réaliste ; personne ne doit pouvoir la modifier.

## Objectif

Tables `AccessLog` et `AdminAuditLog` en ajout seul, protégées par une chaîne d’empreintes.

## Périmètre

- Identifiants `bigint`, `PrevHash`, `RowHash = SHA-256(PrevHash || contenu canonique)`.
- Ajout dans une transaction sous verrou consultatif PostgreSQL pour garder l’ordre.
- Migration qui retire `UPDATE` et `DELETE` au rôle `joignable_app` sur ces tables.
- Adresse IP et appareil stockés sous forme d’empreintes.
- Service de vérification de la chaîne (utilisé par JOI-044).

## Critères d’acceptation

- [ ] Test d’intégration : un `UPDATE` sur `AccessLog` avec le rôle de l’application est refusé par PostgreSQL.
