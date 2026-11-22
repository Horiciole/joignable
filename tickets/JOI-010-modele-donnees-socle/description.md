# JOI-010 · Modèle de données socle : utilisateurs, vérifications, consentements, invitations

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M2 — Vérification des numéros |
| Dépend de | [JOI-001](../JOI-001-mise-en-place-depot/) |
| Références | Spécifications techniques §4 (Users, UserRoles, Verifications, ConsentDocuments, ConsentRecords, PilotInvites) |

## Contexte

Les parcours d’inscription et de connexion ont besoin des premières tables métier.

## Objectif

Créer les entités, leurs configurations EF Core et la migration, selon les conventions des spécifications §4.

## Périmètre

- Entités `User`, `UserRole`, `Verification`, `ConsentDocument`, `ConsentRecord`, `PilotInvite`.
- Identifiants `uuid` v7 (`Guid.CreateVersion7()`), dates `timestamptz` UTC, énumérations en texte avec contrainte `CHECK`.
- Champs `*Enc` en `bytea` (chiffrés par `IFieldEncryptor` avec identifiant de ligne et nom de colonne), `*Hash` en `bytea` (empreintes `ILookupHasher`).
- Index et unicité : `PhoneHash` unique, `EmailHash` unique s’il existe, `ProviderMessageId` unique, `(ExpectedPhoneHash, Status)`, `(Kind, Version)` unique.
- Colonne `SecurityStamp` sur `Users` (spécifications §5).
- Dépôts ou requêtes dans la couche Application, sans exposer de numéro en clair.

## Hors périmètre

- Profils et relations : JOI-020.

## Critères d’acceptation

- [ ] Migration générée, rétrocompatible, appliquée sur une base vide.
- [ ] Test d’intégration : une valeur `PhoneEnc` copiée d’une ligne à l’autre ne se déchiffre pas.
- [ ] `dotnet ef migrations has-pending-model-changes` ne signale rien en CI.
