# JOI-XXX · Afficher la date de la dernière connexion dans les réglages

> **Ticket d’exemple.** Il montre la forme attendue d’un ticket ; il ne fait pas partie du MVP. Pour créer un ticket, copiez ce dossier, renommez-le `JOI-NNN-titre-court` et remplacez le contenu.

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M3 — Profil et relations |
| Dépend de | [JOI-016](../JOI-016-connexion-sessions/), [JOI-026](../JOI-026-reglages-droits-personnes/) |
| Références | Spécifications techniques §4 (`Users.LastLoginAt`), §5 (session) |

## Contexte

Un titulaire qui craint qu’on ait utilisé son téléphone n’a aucun moyen de savoir quand son compte a servi pour la dernière fois.

## Objectif

Afficher, dans les réglages, la date et l’heure de la dernière connexion, pour qu’un titulaire repère un usage qu’il ne reconnaît pas.

## Périmètre

- Mettre à jour `Users.LastLoginAt` à chaque connexion réussie.
- Afficher « Dernière connexion : le 21 novembre 2026 à 06 h 30 » dans `/reglages`, en heure du Cameroun.
- Lien vers « Se déconnecter de tous les appareils ».

## Hors périmètre

- Historique complet des connexions (une seule date suffit pour la v1).

## Critères d’acceptation

- [x] La date affichée est celle de la connexion précédente, pas de la connexion en cours.
- [x] L’heure est affichée en heure du Cameroun (UTC+1).
- [x] Test d’intégration couvrant la mise à jour de `LastLoginAt`.
