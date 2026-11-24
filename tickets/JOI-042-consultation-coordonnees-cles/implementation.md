# Implémentation

## Ce qui a été fait

- `src/Joignable.Web/Pages/Admin/Contact.cshtml(.cs)` : `/admin/coordonnees/{id:guid}`, `[RequireRecentSecondFactor]`, motif (`Requisition`, `UpheldReport`, `TechnicalIncident`) et référence obligatoires, refus d’une référence contenant une coordonnée, `AdminAuditLog` (`ContactViewed`, `User`, identifiant, motif) écrit avant `UserContacts.ReadPhone`/`ReadEmail`, `no-store`. Un compte par requête ; limite de 30 requêtes par minute du dossier `/Admin`.
- `src/Joignable.Infrastructure/Security/DataProtectionKeyEncryption.cs` : `FieldXmlEncryptor` et `FieldXmlDecryptor` ; branchés dans `WebSetup.cs` (`KeyManagementOptions.XmlEncryptor`).
- Rotation :
  - `User.ReplaceCiphertexts`, `OutboxMessage.ReplaceRecipientCiphertext`, `UserContacts.Reencrypt` ;
  - `ReencryptionJob` dans `src/Joignable.Infrastructure/Jobs/Jobs.cs` (quotidien, verrou propre).

## Comment c’est vérifié

- Tests d’intégration dans `AdminTests` (espion qui compte les déchiffrements de `PhoneEnc` et `EmailEnc`) :
  - **sans motif**, ou avec une référence contenant un numéro : refus, **aucun déchiffrement**, aucune ligne `ContactViewed` ;
  - **second facteur de plus de 15 minutes** : affichage et envoi renvoyés vers la saisie du code (`recent=1`), aucun déchiffrement ; un code frais ramène à la page ;
  - avec motif : numéro affiché (absent du formulaire), `no-store`, un seul déchiffrement, ligne `ContactViewed` avec le motif ;
  - clés Data Protection en base : toutes chiffrées, aucun élément `<value>` en clair ;
  - rotation : compte créé avec la clé `test`, nouvelle clé courante `k2`, la tâche réécrit le numéro, qui se relit à l’identique.
- À la main en développement : l’ancienne clé Data Protection, non chiffrée, reste lisible ; plus d’avertissement `No XML encryptor configured`.
