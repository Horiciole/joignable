# JOI-048 · Revue de sécurité avant le pilote

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M5 — Administration et durcissement |
| Dépend de | [JOI-042](../JOI-042-consultation-coordonnees-cles/), [JOI-043](../JOI-043-anti-abus/) |
| Références | Spécifications techniques §10, §11 (non-régression de sécurité)<br>Spécifications techniques §12 (M5 : liste de contrôle de sécurité) |

## Contexte

Le jalon M5 se ferme sur une liste de contrôle de sécurité validée.

## Objectif

Vérifier systématiquement les protections avant d’ouvrir le pilote.

## Périmètre

- Liste de contrôle : en-têtes et CSP, `no-store`, cookies, autorisations sur les ressources (un titulaire ne voit jamais les données d’un autre), énumération, limites de débit, téléversements, secrets, image Docker en lecture seule.
- Test automatique : aucun numéro dans les sorties du journal technique sur un parcours complet.
- Analyse des dépendances et des secrets à jour.
- Correction ou acceptation documentée de chaque point.

## Critères d’acceptation

- [ ] Liste de contrôle remplie et jointe à ce ticket.
