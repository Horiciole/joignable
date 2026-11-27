# Implémentation

## Ce qui a été fait

- `/demandeur` puis `/demandeur/verifier` : compte de demandeur par preuve WhatsApp (vérification `RequesterPhone`, repli SMS possible) ; un titulaire existant garde son compte. Interrupteur `RequesterSignupOpen` (fermé pendant le pilote : seuls les titulaires inscrits demandent ; ouvert en développement).
- `/verification-identite` : nom et prénom déclarés, photo de la pièce et selfie (`capture`), statut (en cours, approuvée, refusée avec motif) ; `Permissions-Policy: camera=(self)` sur cette page seulement.
- `IdentityService.SubmitAsync` : 5 Mo au plus, **type réel contrôlé par signature** (JPEG, PNG), **réencodage en JPEG sans métadonnées** (ImageSharp 4.1.4 ; la 3.1.12 a des vulnérabilités connues), 2000 px au plus.
- `EncryptedIdentityFileStore` : fichiers chiffrés par l’application (AES-256-GCM, identifiant de la vérification et type en données authentifiées), nom de fichier aléatoire, dossier `Identity:StorageDirectory` (volume Docker `identity-data` en production).
- Table `IdentityChecks` (`RetainUntil` à un an) ; politique `RequireVerifiedRequester` lue en base à chaque requête (`VerifiedRequesterHandler`) : l’approbation vaut sans reconnexion.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/AccessTests.cs` `DevenirDemandeur_NumeroPuisPieceDIdentiteChiffree` : parcours complet ; **le fichier sur le disque ne contient ni signature PNG ni JFIF** ; l’image relue par l’administration est un JPEG ; consultation et approbation journalisées.
- `PieceDIdentite_TexteDeguiseEnImageRefuse` (fausse signature, texte).
