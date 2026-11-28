# JOI-043 · Détection d’abus, limites de débit complètes et captcha

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M5 — Administration et durcissement |
| Dépend de | [JOI-033](../JOI-033-demande-acces/), [JOI-038](../JOI-038-signalement-abus/) |
| Références | Cahier des charges §10 (anti-scraping et anti-abus)<br>Spécifications techniques §10 (limites de débit, détection d’abus) |

## Contexte

Le principal risque est l’usage pour harceler, pister ou arnaquer.

## Objectif

Rendre les abus visibles et coûteux.

## Périmètre

- Toutes les limites du tableau §10, avec réponses `429` testées.
- Tâche toutes les 15 minutes : beaucoup de profils différents avec un motif identique, rafales nocturnes, compte neuf à fort volume → signalement automatique « Système » et alerte.
- Captcha respectueux de la vie privée, activé seulement au-delà des seuils.
- Interrupteur `ReadOnlyMode` effectif : toutes les écritures refusées avec un message clair.

## Critères d’acceptation

- [x] Tests d’intégration de chaque limite et de chaque règle de détection.
