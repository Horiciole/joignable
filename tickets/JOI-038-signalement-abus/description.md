# JOI-038 · Signalement d’un abus

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M4 — Demande d’accès |
| Dépend de | [JOI-035](../JOI-035-journal-acces-chaine/) |
| Références | Cahier des charges §8 (signalement)<br>Spécifications techniques §3 (route `/signalement/{id}`), §4 (Reports) |

## Contexte

Le titulaire comme le proche peuvent signaler un accès qu’ils jugent abusif.

## Objectif

Créer un signalement lié à une ligne de journal, et déclencher la suspension préventive si nécessaire.

## Périmètre

- Page `/signalement/{id}` accessible depuis le journal et depuis l’e-mail de notification (lien signé pour le proche sans compte).
- Table `Reports` (auteur, texte, statut, décision).
- Signalement sérieux : suspension préventive du demandeur (décidée par la modération en M5, automatique au besoin selon les règles retenues).
- Accusé de réception à l’auteur.

## Hors périmètre

- Instruction et sanctions : JOI-041.

## Critères d’acceptation

- [ ] Le bouton est rouge Braise, conformément à la charte.
