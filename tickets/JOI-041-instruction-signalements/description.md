# JOI-041 · Instruction des signalements et sanctions

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M5 — Administration et durcissement |
| Dépend de | [JOI-038](../JOI-038-signalement-abus/), [JOI-040](../JOI-040-super-administrateur-2fa/) |
| Références | Cahier des charges §8 (traitement et sanctions)<br>Spécifications techniques §3 (route `/admin/signalements`) |

## Contexte

La modération examine chaque signalement et décide d’une suite.

## Objectif

Instruire un signalement et appliquer avertissement, suspension ou bannissement.

## Périmètre

- Liste par statut, détail avec la ligne de journal, le motif et l’historique du demandeur.
- Décisions : rejet, avertissement, suspension, bannissement du compte, de la pièce d’identité (empreinte) et du numéro.
- Extrait de journal exportable pour une plainte ou une réquisition.
- Toutes les actions dans `AdminAuditLog`.

## Critères d’acceptation

- [x] Un compte banni ne peut plus se réinscrire avec le même numéro ni la même pièce.
