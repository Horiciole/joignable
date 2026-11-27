# JOI-030 · Vérification d’identité du demandeur

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M4 — Demande d’accès |
| Dépend de | [JOI-016](../JOI-016-connexion-sessions/) |
| Références | Cahier des charges §10 (identité des demandeurs)<br>Spécifications techniques §3 (route `/verification-identite`), §4 (IdentityChecks), §8 (pièces d’identité) |

## Contexte

Seul un demandeur dont l’identité est vérifiée peut obtenir un contact. La vérification se fait une seule fois.

## Objectif

Recueillir le numéro prouvé, la pièce d’identité et un selfie, stockés chiffrés.

## Périmètre

- Vérification du numéro du demandeur (`RequesterPhone`), si ce n’est pas déjà un titulaire vérifié.
- Envoi de la pièce et du selfie : JPEG ou PNG, 5 Mo au maximum, réencodés pour retirer les métadonnées, contrôle du type réel.
- Stockage chiffré sur le volume dédié (clé distincte), table `IdentityChecks`, `RetainUntil` (un an après la dernière activité, à valider).
- Statut visible par le demandeur : soumise, approuvée, refusée (avec motif).
- `Permissions-Policy` : autoriser la caméra sur cette page seulement.

## Hors périmètre

- Décision de la modération : JOI-031.

## Critères d’acceptation

- [x] Aucune image n’est servie sans passer par la page d’administration ; aucune trace en clair sur le disque.
