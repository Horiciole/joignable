# JOI-023 · Ajout d’un proche et invitation (écran 3)

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M3 — Profil et relations |
| Dépend de | [JOI-020](../JOI-020-profil-titulaire/) |
| Références | Cahier des charges §4.2<br>Spécifications techniques §4 (Relations), §3 (route `/proches/ajouter`)<br>Maquette : écran 3 |

## Contexte

Le titulaire déclare ses proches ; chacun devra consentir et prouver son numéro.

## Objectif

Saisir un proche et lui envoyer l’invitation depuis le WhatsApp du titulaire.

## Périmètre

- Table `Relations` : nom, prénom, numéro chiffré et empreinte, e-mail facultatif chiffré, lien (parent, conjoint, ami…), priorité, mode, statut, jeton d’invitation (empreinte), expiration à 7 jours.
- Formulaire : nom, prénom, numéro, e-mail facultatif, lien en pastilles, ordre de priorité.
- Bouton qui ouvre WhatsApp avec un message pré-rempli contenant le lien `/i/{jeton}` (jeton de 256 bits), envoyé par le titulaire lui-même.
- Statut « En attente » jusqu’à la validation ; un proche en attente n’est jamais divulgué.
- Unicité `(ProfileId, PhoneHash)` ; refus de son propre numéro.
- Renvoyer l’invitation (nouveau jeton) ; expiration par la tâche de fond.

## Hors périmètre

- Validation par le proche : JOI-024.

## Critères d’acceptation

- [ ] Le message pré-rempli ne contient aucune donnée autre que le prénom du titulaire et le lien.
