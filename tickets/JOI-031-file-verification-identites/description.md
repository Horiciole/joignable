# JOI-031 · File de vérification des identités (administration)

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M4 — Demande d’accès |
| Dépend de | [JOI-030](../JOI-030-verification-identite/), [JOI-040](../JOI-040-super-administrateur-2fa/) |
| Références | Cahier des charges §2 (équipe de modération)<br>Spécifications techniques §3 (route `/admin/identites`) |

## Contexte

Pendant le pilote, les identités sont contrôlées à la main.

## Objectif

Le super administrateur approuve ou refuse les demandes de vérification.

## Périmètre

- Liste des demandes soumises, par ancienneté.
- Affichage de la pièce et du selfie déchiffrés en flux, jamais mis en cache.
- Approbation (rôle `Requester` et revendication de vérification) ou refus avec motif ; notification au demandeur.
- Chaque consultation et décision écrite dans `AdminAuditLog`.

## Critères d’acceptation

- [ ] Une décision est tracée avec l’administrateur, la date et le motif.
