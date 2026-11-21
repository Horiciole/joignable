# JOI-040 · Espace super administrateur et second facteur

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M4 — Demande d’accès |
| Dépend de | [JOI-016](../JOI-016-connexion-sessions/), [JOI-035](../JOI-035-journal-acces-chaine/) |
| Références | Cahier des charges §2 (super administrateur), §10<br>Spécifications techniques §5 (second facteur, rôles) |

## Contexte

Une seule personne nommée administre l’application pendant le lancement, avec des garde-fous forts.

## Objectif

Accès administrateur protégé par TOTP, journalisé, à session courte.

## Périmètre

- Super administrateur désigné par la configuration au déploiement (empreinte de son numéro), au plus un secours.
- Enrôlement TOTP obligatoire à la première connexion (Otp.NET), secret chiffré, codes de secours à imprimer.
- Session de 2 heures absolues ; second facteur récent exigé pour les actions sensibles.
- Liste blanche d’adresses IP en option.
- Tableau de bord minimal : files en attente, alertes.
- Limite de 30 requêtes par minute sur les pages d’administration.

## Critères d’acceptation

- [ ] Sans second facteur validé, aucune page `/admin` n’est accessible (politique `RequireSuperAdmin`).
