# JOI-022 · Pages publiques du QR et du code (écran 6)

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M3 — Profil et relations |
| Dépend de | [JOI-020](../JOI-020-profil-titulaire/) |
| Références | Cahier des charges §4.4, §6 (visiteur)<br>Spécifications techniques §3 (routes `/p/{jeton}`, `/c/{code}`), §10 (énumération des profils, limites)<br>Maquette : écran 6 |

## Contexte

Quiconque scanne un QR arrive sur une page minimale ; aucun contact n’y figure.

## Objectif

Afficher au plus le prénom (si autorisé) et inviter à s’identifier, sans permettre l’énumération des profils.

## Périmètre

- `/p/{jeton}` : prénom si `ShowFirstName`, explication, bouton vers la demande d’accès (`/demande/{jeton}`).
- `/c/{code}` : saisie ou lien, redirection vers `/p/{jeton}`.
- Réponses « introuvable » identiques en message et en temps de réponse approximatif.
- Limites : 30 requêtes par minute et par IP ; 100 codes introuvables par jour et par IP, puis captcha (JOI-043).
- Aucune ressource tierce, `noindex`, `no-store`.

## Critères d’acceptation

- [ ] Test : un jeton révoqué ou un profil supprimé donne exactement la même réponse qu’un jeton inconnu.
