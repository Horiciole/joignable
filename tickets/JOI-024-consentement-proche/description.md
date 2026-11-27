# JOI-024 · Page d’invitation et consentement du proche (écran 5)

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M3 — Profil et relations |
| Dépend de | [JOI-023](../JOI-023-ajout-relation/), [JOI-011](../JOI-011-documents-consentement/), [JOI-012](../JOI-012-webhook-whatsapp/) |
| Références | Cahier des charges §4.2 (étapes 3 à 5), §6 (modes direct et relais)<br>Spécifications techniques §3 (route `/i/{jeton}`), §6 (Purpose Relation)<br>Maquette : écran 5 |

## Contexte

Une relation n’existe que si le proche a consenti et prouvé qu’il possède le numéro.

## Objectif

Le proche accepte ou refuse, choisit son mode, puis valide son numéro par WhatsApp (ou SMS en repli).

## Périmètre

- Page `/i/{jeton}` : qui l’invite, ce qui est enregistré et qui peut le voir, politique de consentement.
- Choix du mode : « direct » (seul mode possible sans compte) ou « relais » (exige un compte).
- Refus : statut `Refused`, coordonnées effacées.
- Acceptation : vérification `Relation` ; le message doit venir du numéro déclaré.
- À la validation : statut `Validated`, `ValidatedVia`, `ConsentRecord`, notification au titulaire (application et e-mail).
- Proche déjà inscrit : validation depuis son compte avec notification gratuite.

## Critères d’acceptation

- [x] Le titulaire ne peut pas valider à la place de son proche (test : code correct envoyé depuis le numéro du titulaire, ignoré).
