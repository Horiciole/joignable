# JOI-025 · Modifier, réordonner et retirer un proche ; retrait par le proche

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M3 — Profil et relations |
| Dépend de | [JOI-024](../JOI-024-consentement-proche/) |
| Références | Cahier des charges §3 (contrôle permanent), §4.5<br>Spécifications techniques §3 (route `/proches/{id}`), §8 (droits des personnes) |

## Contexte

Le titulaire et chaque proche peuvent se retirer à tout moment, avec effet immédiat.

## Objectif

Gérer la liste des proches et permettre au proche de se retirer sans justification.

## Périmètre

- Page `/proches/{id}` : modifier le lien et la priorité, retirer.
- Réordonnancement des priorités sans trou ni doublon.
- Lien de désinscription dans l’invitation et retrait depuis le compte du proche.
- Retrait : statut `Withdrawn`, `PhoneEnc` et `EmailEnc` vidés immédiatement ; les journaux ne gardent que des identifiants.
- Changement de mode par le proche (direct ↔ relais).

## Critères d’acceptation

- [x] Après un retrait, le proche n’apparaît plus dans aucune décision d’accès (test d’intégration).
