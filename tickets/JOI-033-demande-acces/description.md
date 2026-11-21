# JOI-033 · Demande d’accès : motif et déclaration sur l’honneur (écran 7)

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M4 — Demande d’accès |
| Dépend de | [JOI-030](../JOI-030-verification-identite/), [JOI-022](../JOI-022-pages-publiques/) |
| Références | Cahier des charges §4.3<br>Spécifications techniques §3 (route `/demande/{jeton}`), §4 (AccessRequests), §7<br>Maquette : écran 7 |

## Contexte

Le demandeur explique pourquoi il cherche à joindre un proche et s’engage sur l’honneur.

## Objectif

Créer une demande d’accès valide et appliquer le service de décision.

## Périmètre

- Motif dans une liste (personne injoignable, urgence médicale, accident, autre) et explication libre.
- Déclaration sur l’honneur rappelant que le faux motif est sanctionnable (encadré Braise).
- Calcul des quotas (`QuotaPolicy`) et construction de l’`AccessContext`.
- Table `AccessRequests` ; redirection vers la révélation ou le relais.
- Quota dépassé : refus clair et alerte à la modération.

## Critères d’acceptation

- [ ] Chaque issue du tableau de décision a son message à l’écran (tests d’intégration).
