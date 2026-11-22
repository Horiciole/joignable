# Implémentation

## Ce qui a été fait

- Domaine (`src/Joignable.Domain/Audit/`) :
  - `AuditChain.cs` : `RowHash = SHA-256(PrevHash || version || champs)`, chaque champ précédé de sa longueur (−1 pour nul), dates tronquées à la microseconde (précision de PostgreSQL) avant hachage ; `Genesis` (32 octets nuls) pour la première ligne.
  - `AuditEntries.cs` : `AccessLogEntry` et `AdminAuditEntry`, avec `CanonicalFields()` (tout sauf l’identifiant et les empreintes de chaîne) et `Seal(prev, row)`.
- Application (`src/Joignable.Application/Audit/IAuditLog.cs`) : `IAuditLog` (`AppendAccessAsync`, `AppendAdminAsync`) et `IAuditChainVerifier` (vérification complète, ou à partir d’une ancre pour les purges de JOI-044).
- Infrastructure :
  - `Audit/AuditLog.cs` : ajout sous `pg_advisory_xact_lock` (une clé par journal), dans la transaction en cours s’il y en a une, sinon dans sa propre transaction ; lecture de la dernière empreinte sous verrou, scellement, enregistrement. Adresse IP et appareil passés par `ILookupHasher` avec un préfixe d’usage (`ip:`, `device:`).
  - `AuditChainVerifier` : parcours en flux par identifiant croissant ; renvoie le premier identifiant dont `PrevHash` ou `RowHash` ne correspond pas.
  - `Persistence/Configurations/AuditConfiguration.cs` : identifiants `bigint` `GENERATED ALWAYS AS IDENTITY`, aucune clé étrangère, index `(ProfileId, At)`, `(RequesterId, At)`, `RequestId`, `(AdminId, At)`, `(TargetKind, TargetId)`.
  - Migration `JournauxAjoutSeul` : création des tables puis `REVOKE UPDATE, DELETE, TRUNCATE` au rôle `joignable_app` (s’il existe) et `REVOKE ALL … FROM PUBLIC`.
- Tests : `JoignableFactory` expose `AppConnectionString` (rôle de l’application) et `AdminConnectionString` (superutilisateur du conteneur).

## Comment c’est vérifié

- Tests unitaires `Joignable.Domain.Tests/Security/AuditChainTests.cs` (déterminisme, sensibilité à chaque champ et à l’empreinte précédente, pas d’ambiguïté de découpage).
- Tests d’intégration `Joignable.Web.IntegrationTests/AuditLogTests.cs` sur PostgreSQL avec les rôles de production :
  - `RoleDeLApplication_NePeutNiModifierNiSupprimer` : `UPDATE`, `DELETE` et `TRUNCATE` refusés (`42501`) sur les deux journaux ;
  - `Ajouts_FormentUneChaineIntacte_MemeEnParallele` : 20 ajouts simultanés, chaîne intacte ;
  - `AdresseEtAppareil_StockesEnEmpreinte` ;
  - `ModificationParUnSuperutilisateur_EstDetecteeParLaVerification` : la ligne altérée est désignée.
- `dotnet ef migrations has-pending-model-changes` : aucun changement.
