# Décisions techniques

## Retenues

- **Énumérations en texte par convention globale** (`ConfigureConventions`) pour toutes les énumérations de `Joignable.Domain.Enums`, plus une contrainte `CHECK` générée par colonne (`EnumConventions`). Ajouter une valeur produit une migration, ce qui est voulu.
- **Chiffrement explicite dans les services** (`UserContacts`), pas de convertisseur de valeur EF : l’identifiant de ligne, donnée authentifiée, n’est pas disponible dans un convertisseur. L’identifiant v7 est donc choisi avant le chiffrement.
- **Entité `UserRoleAssignment`** pour la table `UserRoles` : le nom `UserRole` est déjà pris par l’énumération des rôles.
- **Dépôts par agrégat dans la couche Application** (`IUserRepository`, `IVerificationRepository`, `IConsentRepository`, `IPilotInviteRepository`) et `IUnitOfWork` implémenté par le `DbContext`. Les recherches prennent la valeur normalisée et l’implémentation n’envoie que l’empreinte à la base.
- **Concurrence optimiste par `xmin`** sur `Verifications` et `PilotInvites` : deux messages ou deux inscriptions simultanés ne consomment pas deux fois la même ligne.
- **`PilotInvites.CreatedBy` nullable**, clé étrangère `SET NULL` : un code peut être créé hors application (script d’amorçage) avant qu’un super administrateur existe.
- **`ConsentRecords.SubjectId` sans clé étrangère** : il désigne un utilisateur ou une relation selon `SubjectKind`.

## Écartées

- Interface `IAppDbContext` exposant des `DbSet` à la couche Application : elle y ferait entrer EF Core.
- Énumérations PostgreSQL natives (`CREATE TYPE`) : migrations plus lourdes pour ajouter une valeur, sans gain pour le pilote.
