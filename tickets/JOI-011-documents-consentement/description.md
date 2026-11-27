# JOI-011 · CGU, politique de confidentialité et consentements versionnés

| | |
| --- | --- |
| Statut | En cours |
| Jalon | M2 — Vérification des numéros |
| Dépend de | [JOI-010](../JOI-010-modele-donnees-socle/), [JOI-007](../JOI-007-validation-juridique/) |
| Références | Cahier des charges §4.1 (étape 3), §9 (table des consentements), §11<br>Spécifications techniques §4 (ConsentDocuments, ConsentRecords) |

## Contexte

Le titulaire et chaque proche acceptent une version précise des textes ; la preuve (version, date, canal) est conservée.

## Objectif

Publier les textes dans l’application et enregistrer chaque acceptation.

## Périmètre

- Pages `/cgu`, `/confidentialite`, `/consentement-proche` rendues depuis des fichiers Markdown versionnés dans le dépôt.
- Table `ConsentDocuments` alimentée au démarrage (version, date de publication, empreinte du contenu).
- Service d’enregistrement d’un `ConsentRecord` (titulaire ou relation, canal WhatsApp, SMS ou Web).
- Nouvelle version des CGU : demander une nouvelle acceptation à la connexion suivante.
- Mention explicite de l’accès du super administrateur aux coordonnées pendant le lancement.

## Critères d’acceptation

- [x] L’empreinte enregistrée correspond au texte affiché.
- [x] Une acceptation est liée à la version exacte affichée au moment du clic.
