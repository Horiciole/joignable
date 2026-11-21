# JOI-019 · Outbox, envoi d’e-mails en tâche de fond et socle des tâches planifiées

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M2 — Vérification des numéros |
| Dépend de | [JOI-005](../JOI-005-messagerie-email-lws/), [JOI-010](../JOI-010-modele-donnees-socle/) |
| Références | Spécifications techniques §1 (tâches de fond), §4 (Outbox), §10 (reprises, tâches de fond) |

## Contexte

Les envois ne doivent ni ralentir les pages ni se perdre en cas de panne du serveur SMTP.

## Objectif

Une table `Outbox` traitée par un `BackgroundService`, et un socle commun pour toutes les tâches planifiées.

## Périmètre

- Table `Outbox` (destinataire chiffré, gabarit, données sans coordonnées, essais, prochain essai, date d’envoi).
- Envoi toutes les 15 secondes ; reprises après 1, 5 puis 30 minutes, puis alerte.
- Respect du quota d’envoi de la boîte LWS.
- Gabarits d’e-mail en texte brut (et HTML minimal), en français, sans numéro ni nom de relation.
- Socle `ScheduledJob` : fréquence, verrou consultatif PostgreSQL (une seule instance exécute la tâche), journalisation.
- Tâche d’expiration des vérifications et invitations (toutes les 10 minutes).

## Critères d’acceptation

- [ ] Test d’intégration : serveur SMTP indisponible puis rétabli, l’e-mail finit par partir.
- [ ] Deux instances de l’application n’exécutent pas la même tâche en même temps.
