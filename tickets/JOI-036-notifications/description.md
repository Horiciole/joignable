# JOI-036 · Notifications dans l’application et par e-mail

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M4 — Demande d’accès |
| Dépend de | [JOI-019](../JOI-019-outbox-taches-fond/), [JOI-034](../JOI-034-revelation-relais/) |
| Références | Cahier des charges §6 (notification du titulaire)<br>Spécifications techniques §10 (notifications) |

## Contexte

Le titulaire est prévenu de chaque accès ; le proche en mode relais reçoit la demande.

## Objectif

Notifications sans aucune coordonnée, visibles dans l’application et envoyées par e-mail.

## Périmètre

- Table `Notifications`, pastille sur l’onglet Journal, liste lue ou non lue.
- E-mail via l’Outbox : « un accès a eu lieu », lien vers le journal, bouton « Signaler un abus ».
- Notification de relais dans le compte du proche.
- Jamais de SMS pour les notifications.

## Critères d’acceptation

- [x] Test automatique : aucun gabarit ne contient de numéro ni de nom de relation.
