# JOI-018 · Repli SMS de la vérification

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M2 — Vérification des numéros |
| Dépend de | [JOI-006](../JOI-006-fournisseur-sms/), [JOI-012](../JOI-012-webhook-whatsapp/), [JOI-019](../JOI-019-outbox-taches-fond/) |
| Références | Cahier des charges §5 (repli SMS)<br>Spécifications techniques §6 (repli SMS) |

## Contexte

Certains proches n’ont pas WhatsApp ; d’autres échouent à envoyer le message.

## Objectif

Proposer un code SMS quand WhatsApp n’est pas possible, en maîtrisant le coût.

## Périmètre

- Implémentation de `ISmsSender` pour le fournisseur choisi (JOI-006), clé d’API en secret.
- Code à 6 chiffres valable 10 minutes, saisi dans la page ; empreinte seule en base.
- Activation : « Je n’ai pas WhatsApp », ou après trois essais infructueux.
- Plafonds : 1 SMS par numéro et par jour, plafond mensuel global en configuration, alerte au super administrateur à 80 %.
- Interrupteur `SmsFallbackEnabled`.

## Critères d’acceptation

- [x] Le plafond mensuel atteint bloque l’envoi et prévient le super administrateur, sans casser la page.
