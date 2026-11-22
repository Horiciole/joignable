# JOI-016 · Connexion par WhatsApp et gestion des sessions

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M2 — Vérification des numéros |
| Dépend de | [JOI-012](../JOI-012-webhook-whatsapp/) |
| Références | Spécifications techniques §5 (session, rôles), §6 (Purpose Login) |

## Contexte

Pas de mot de passe : on se reconnecte en prouvant à nouveau la possession du numéro.

## Objectif

Se connecter, rester connecté selon son rôle, et pouvoir couper toutes ses sessions.

## Périmètre

- Page `/connexion` : numéro, vérification `Login` par WhatsApp (même page d’attente que l’inscription).
- Durées : 30 jours glissants pour un titulaire, 12 heures pour un demandeur, 2 heures absolues pour le super administrateur.
- Revendication `SecurityStamp` vérifiée à chaque requête avec un cache d’une minute ; compte suspendu ou banni refusé dès la requête suivante.
- Déconnexion, et « Se déconnecter de tous les appareils » (régénère le `SecurityStamp`).
- Message neutre si le numéro n’a pas de compte.

## Hors périmètre

- Second facteur du super administrateur : JOI-040.

## Critères d’acceptation

- [ ] Tests d’intégration : expiration par rôle, suspension effective à la requête suivante, coupure de toutes les sessions.
