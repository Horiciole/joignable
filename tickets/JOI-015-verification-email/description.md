# JOI-015 · Vérification de l’adresse e-mail par lien

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M2 — Vérification des numéros |
| Dépend de | [JOI-005](../JOI-005-messagerie-email-lws/), [JOI-019](../JOI-019-outbox-taches-fond/) |
| Références | Cahier des charges §4.1 (étape 2) |

## Contexte

L’e-mail sert aux notifications d’accès ; il doit être vérifié.

## Objectif

Envoyer un lien à usage unique et marquer l’adresse vérifiée au clic.

## Périmètre

- Jeton de 256 bits, empreinte seule en base, expiration 24 heures, usage unique.
- Route `/email/verifier/{jeton}`, renvoi possible depuis les réglages.
- Changement d’adresse : nouvelle vérification, l’ancienne reste active jusque-là.

## Critères d’acceptation

- [x] Un lien expiré ou déjà utilisé affiche un message clair et propose un renvoi.
