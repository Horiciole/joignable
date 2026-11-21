# JOI-017 · Codes d’invitation du pilote

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M2 — Vérification des numéros |
| Dépend de | [JOI-010](../JOI-010-modele-donnees-socle/) |
| Références | Spécifications techniques §4 (PilotInvites), §11 (RegistrationOpen) |

## Contexte

Pendant le pilote fermé, l’inscription exige un code d’invitation généré par le super administrateur.

## Objectif

Générer, distribuer et consommer des codes d’invitation à usage unique.

## Périmètre

- Génération par lot (commande d’administration en ligne de commande au départ, page d’administration en M5), expiration configurable.
- Seule l’empreinte du code est stockée ; le code est affiché une seule fois.
- Consommation atomique à l’inscription (`UsedByUserId`, `UsedAt`).
- Interrupteur `RegistrationOpen` : à vrai, le champ disparaît.

## Critères d’acceptation

- [ ] Un code ne sert qu’une fois, même avec deux inscriptions simultanées.
