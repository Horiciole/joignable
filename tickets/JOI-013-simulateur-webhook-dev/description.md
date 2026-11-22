# JOI-013 · Simulateur de webhook WhatsApp pour le développement

| | |
| --- | --- |
| Statut | En cours |
| Jalon | M2 — Vérification des numéros |
| Dépend de | [JOI-012](../JOI-012-webhook-whatsapp/) |
| Références | Spécifications techniques §11 (environnements : simulateur de webhook) |

## Contexte

Sans simulateur, chaque test du parcours d’inscription exigerait un vrai téléphone et le compte Meta.

## Objectif

Pouvoir « envoyer » un message WhatsApp signé vers l’application locale.

## Périmètre

- Page de développement `/dev/whatsapp` (visible en développement uniquement) : numéro expéditeur et texte, envoi d’une requête signée au webhook.
- Ou commande `scripts/simulate-whatsapp.sh <numéro> <texte>` qui calcule la signature HMAC.
- Réutilisé par les tests Playwright (requête signée).

## Critères d’acceptation

- [ ] Un parcours d’inscription complet se fait en local sans téléphone.
