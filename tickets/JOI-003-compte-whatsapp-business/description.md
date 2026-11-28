# JOI-003 · Compte WhatsApp Business Platform et vérification de l’entreprise

| | |
| --- | --- |
| Statut | En cours |
| Jalon | M0 — Cadrage |
| Dépend de | — |
| Références | Cahier des charges §5 (prérequis techniques)<br>Spécifications techniques §6 (prérequis Meta), §12 (M0) |

## Contexte

Toute la vérification des numéros repose sur des messages WhatsApp entrants reçus par webhook. Sans compte Meta configuré, les jalons M2 et M3 ne peuvent pas être validés sur un vrai téléphone.

## Objectif

Recevoir un message WhatsApp de test sur l’URL de webhook de la recette.

## Périmètre

- Compte Meta Business, vérification de l’entreprise (structure porteuse à définir avec le juriste, JOI-007).
- Application Meta avec le produit WhatsApp, numéro dédié enregistré sur l’API Cloud (pas sur l’application WhatsApp classique).
- Abonnement au champ `messages` du webhook, jeton de vérification et secret d’application rangés dans les secrets.
- Numéro de test Meta pour la recette, à confirmer.

## Hors périmètre

- Code du webhook : JOI-012.

## Critères d’acceptation

- [ ] Le numéro de l’application est actif sur l’API Cloud.
- [ ] Un message envoyé depuis un téléphone arrive sur le webhook de la recette (signature valide).
- [ ] Le secret d’application et le jeton de vérification sont dans `deploy/secrets/`, jamais dans le dépôt.
