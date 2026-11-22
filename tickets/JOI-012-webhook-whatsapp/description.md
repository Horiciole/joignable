# JOI-012 · Webhook WhatsApp entrant

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M2 — Vérification des numéros |
| Dépend de | [JOI-010](../JOI-010-modele-donnees-socle/), [JOI-003](../JOI-003-compte-whatsapp-business/) |
| Références | Cahier des charges §5<br>Spécifications techniques §6 (déroulé technique, limites et cas d’erreur), §10 (limites de débit) |

## Contexte

La preuve de possession d’un numéro est un message WhatsApp envoyé par la personne elle-même ; WhatsApp garantit le numéro de l’expéditeur.

## Objectif

Recevoir les messages, vérifier leur authenticité et faire correspondre le code à une vérification en attente, sans jamais répondre.

## Périmètre

- `GET /webhooks/whatsapp` : renvoie `hub.challenge` si `hub.verify_token` correspond.
- `POST /webhooks/whatsapp` : corps limité à 256 Ko, signature `X-Hub-Signature-256` vérifiée à temps constant sur le corps brut, sinon `401` sans rien lire.
- Extraction de l’expéditeur, de l’identifiant du message et du texte ; normalisation E.164 puis empreinte.
- Recherche de la vérification en attente, non expirée, par empreinte du numéro et du code ; 5 essais au maximum.
- Idempotence par `ProviderMessageId` unique.
- Réponse `200` rapide dans tous les cas valides, aucun message sortant.
- Distribution de l’effet selon `Purpose` (Register, Login, Relation, RequesterPhone) vers un gestionnaire par usage.
- Limite de débit globale : 600 requêtes par minute.

## Hors périmètre

- Effets métier de chaque usage : JOI-014, JOI-016, JOI-024, JOI-030.

## Critères d’acceptation

- [x] Tests d’intégration : signature valide, invalide, absente ; corps trop gros ; message rejoué ; bon code depuis un autre numéro (ignoré) ; mauvais code depuis le bon numéro (essai compté).
- [x] Aucun corps de message ni numéro dans les journaux, seulement des identifiants.
