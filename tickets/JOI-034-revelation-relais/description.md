# JOI-034 · Révélation du contact prioritaire et relais (écran 8)

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M4 — Demande d’accès |
| Dépend de | [JOI-033](../JOI-033-demande-acces/), [JOI-035](../JOI-035-journal-acces-chaine/) |
| Références | Cahier des charges §6 (révélation progressive, modes)<br>Spécifications techniques §3 (route `/demande/{id}/contact`), §7 (ContactRevealService)<br>Maquette : écran 8 |

## Contexte

C’est le seul chemin vers un numéro en clair.

## Objectif

Montrer un seul contact à la fois, ou relayer la demande, avec journalisation préalable.

## Périmètre

- `ContactRevealService` : décision, ligne `AccessLog` écrite dans une transaction avant toute révélation, déchiffrement, notification du titulaire, réponse `no-store`.
- Écran : nom du proche, lien, numéro avec bouton d’appel (`tel:`) et WhatsApp.
- « Il ne répond pas » : confirmation, contact suivant, dans la limite de trois par demande.
- Mode relais : notification dans le compte du proche avec un résumé de la demande ; le demandeur voit que la demande a été transmise.
- Jamais de numéro dans une URL ni dans un journal technique.

## Critères d’acceptation

- [ ] Tests de propriété : jamais de révélation sans ligne de journal ; jamais deux contacts sans confirmation.
- [ ] Si l’écriture du journal échoue, rien n’est montré.
