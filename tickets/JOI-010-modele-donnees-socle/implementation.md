# Implémentation

## Ce qui a été fait

- Domaine (`src/Joignable.Domain/`) :
  - `Users/User.cs` : coordonnées chiffrées et empreintes, statut, `SecurityStamp` renouvelé à chaque changement de statut ou de second facteur, rôles sans doublon ; `Users/UserRoleAssignment.cs`.
  - `Verifications/Verification.cs` : création avec durée de vie, `TryVerify` (garde `ProviderMessageId`), `RegisterFailedAttempt` (échec au 5ᵉ essai), `ExpireIfDue`.
  - `Consents/ConsentDocument.cs`, `Consents/ConsentRecord.cs`, `Invites/PilotInvite.cs` (`TryUse` à usage unique).
  - `Enums/Enums.cs` : `ConsentDocumentKind`, `ConsentSubjectKind`, `ConsentProof`.
- Application (`src/Joignable.Application/`) : interfaces de dépôts, `IUnitOfWork`, `Users/UserContacts.cs` (seul endroit qui chiffre et déchiffre téléphone, e-mail et secret TOTP d’un utilisateur), `Users/EmailNormalizer.cs`.
- Infrastructure (`src/Joignable.Infrastructure/Persistence/`) :
  - `JoignableDbContext.cs` : nouveaux `DbSet`, convention d’énumérations, implémente `IUnitOfWork`.
  - `EnumConventions.cs` : contraintes `CHECK` générées.
  - `Configurations/*.cs` : clés, index uniques (`PhoneHash`, `EmailHash` filtré, `ProviderMessageId`, `(Kind, Version)`, `CodeHash`), index `(ExpectedPhoneHash, Status)` et `(SubjectKind, SubjectId)`, jeton `xmin`.
  - `Repositories/Repositories.cs` et enregistrement dans `DependencyInjection.cs`.
  - Migration `SocleUtilisateursVerifications` : création de tables uniquement (rétrocompatible). Les droits du rôle `joignable_app` viennent des privilèges par défaut de `deploy/postgres/init/01-roles.sh`.

## Comment c’est vérifié

- Tests unitaires `Joignable.Domain.Tests/Model/EntityTests.cs` (essais, expiration, idempotence, `SecurityStamp`, invitations).
- Tests d’intégration `Joignable.Web.IntegrationTests/DataModelTests.cs` sur PostgreSQL migré depuis une base vide :
  - `PhoneEnc_CopieDUneLigneALAutre_NeSeDechiffrePas` ;
  - unicité de `PhoneHash` et de `ProviderMessageId`, contrainte `CHECK` sur `Status`, recherche par empreinte, consentements, invitations à usage unique ;
  - `Modele_SansMigrationEnAttente`.
- `dotnet ef migrations has-pending-model-changes` : aucun changement (déjà exécuté en CI).
