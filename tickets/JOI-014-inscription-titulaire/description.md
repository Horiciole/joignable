# JOI-014 · Inscription du titulaire (écran 1)

| | |
| --- | --- |
| Statut | Terminé |
| Jalon | M2 — Vérification des numéros |
| Dépend de | [JOI-011](../JOI-011-documents-consentement/), [JOI-012](../JOI-012-webhook-whatsapp/), [JOI-017](../JOI-017-invitations-pilote/) |
| Références | Cahier des charges §4.1<br>Spécifications techniques §3 (routes `/inscription`, `/inscription/verifier`), §6<br>Maquette : écran 1 |

## Contexte

Premier parcours de l’application : création du compte par preuve du numéro, sans mot de passe.

## Objectif

Un titulaire invité crée son compte de bout en bout depuis un vrai téléphone.

## Périmètre

- Formulaire : code d’invitation (tant que `RegistrationOpen` est faux), numéro, nom, prénom, ville, e-mail, acceptation des CGU et de la politique de consentement.
- Création de la vérification (code de 8 caractères, 30 minutes), bouton `wa.me` avec message pré-rempli.
- Page d’attente : interrogation de `/inscription/verifier/statut` toutes les 3 secondes avec délai maximal ; sans JavaScript, bouton « J’ai envoyé le message ».
- À la vérification : numéro marqué vérifié, rôle `Holder`, consentements enregistrés, session ouverte, envoi du lien de vérification d’e-mail (JOI-015).
- Limites : 5 vérifications par heure et par numéro, 20 par heure et par adresse IP.
- Option « Afficher mon prénom sur ma page publique ».

## Hors périmètre

- Création du profil public et du QR : JOI-020 (déclenchée à la fin de l’inscription).

## Critères d’acceptation

- [x] Parcours Playwright complet avec le simulateur, à 360 × 640.
- [x] Un numéro déjà inscrit ne crée pas de second compte (message neutre, pas d’énumération).
- [x] Page utilisable sans JavaScript.
