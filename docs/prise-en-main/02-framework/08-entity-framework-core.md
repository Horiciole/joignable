# Entity Framework Core

Entity Framework Core (EF Core) fait correspondre des classes C# à des tables. On écrit des requêtes en LINQ, EF Core les traduit en SQL (ici pour PostgreSQL, via le fournisseur Npgsql), et suit les modifications des objets pour les enregistrer.

Au jalon M1, la base ne contient que la table des clés de protection des données ; les tables métier (`Users`, `Profiles`, `Relations`…) arrivent avec M2 à M4. Le schéma prévu est dans les [spécifications, section 4](../../specifications-techniques.md#4-modèle-de-données).

## Le contexte

[JoignableDbContext.cs](../../../src/Joignable.Infrastructure/Persistence/JoignableDbContext.cs) :

```csharp
public sealed class JoignableDbContext(DbContextOptions<JoignableDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(JoignableDbContext).Assembly);
    }
}
```

- Un **`DbContext`** représente une *unité de travail* : une session avec la base. Il est **scoped** (un par requête HTTP) et n’est pas thread-safe.
- Chaque **`DbSet<T>`** correspond à une table et sert de point de départ aux requêtes.
- **`OnModelCreating`** décrit le modèle. `ApplyConfigurationsFromAssembly` charge toutes les classes `IEntityTypeConfiguration<T>` du projet : c’est là qu’on mettra la configuration de chaque table.

Enregistrement dans [DependencyInjection.cs](../../../src/Joignable.Infrastructure/DependencyInjection.cs) avec `AddDbContext` et `UseNpgsql(connectionString)`.

## Ajouter une entité

Une entité est une classe ordinaire :

```csharp
// src/Joignable.Domain/… ou src/Joignable.Infrastructure/Persistence/… selon le besoin
public sealed class Relation
{
    public Guid Id { get; set; }
    public Guid ProfileId { get; set; }
    public string FirstName { get; set; } = "";
    public byte[]? PhoneEnc { get; set; }
    public byte[] PhoneHash { get; set; } = [];
    public int Priority { get; set; }
    public RelationMode Mode { get; set; }
    public RelationStatus Status { get; set; }
    public DateTimeOffset? ValidatedAt { get; set; }
}
```

Sa configuration, dans une classe à part :

```csharp
internal sealed class RelationConfiguration : IEntityTypeConfiguration<Relation>
{
    public void Configure(EntityTypeBuilder<Relation> builder)
    {
        builder.ToTable("Relations");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.FirstName).HasMaxLength(100);
        builder.Property(r => r.Mode).HasConversion<string>().HasMaxLength(16);    // enum stockée en texte
        builder.HasIndex(r => new { r.ProfileId, r.PhoneHash }).IsUnique();
    }
}
```

Puis le `DbSet` dans le contexte : `public DbSet<Relation> Relations => Set<Relation>();`.

Conventions du projet à respecter (spécifications §4) : identifiants `Guid`, dates `DateTimeOffset` en UTC (`timestamptz`), énumérations en texte avec contrainte `CHECK`, champs chiffrés en `byte[]` suffixés `Enc`, empreintes suffixées `Hash`.

## Lire et écrire

```csharp
// Lire
var profile = await db.Profiles
    .AsNoTracking()                                  // lecture seule : plus rapide, pas de suivi
    .Where(p => p.PublicToken == token && p.DeletedAt == null)
    .Select(p => new { p.Id, p.FirstName })          // ne charger que les colonnes utiles
    .SingleOrDefaultAsync(cancellationToken);

// Écrire
var relation = new Relation { Id = Guid.CreateVersion7(), … };
db.Relations.Add(relation);
await db.SaveChangesAsync(cancellationToken);        // INSERT

relation.Status = RelationStatus.Validated;           // l’objet est suivi par le contexte
await db.SaveChangesAsync(cancellationToken);        // UPDATE de la seule colonne modifiée
```

Points importants :

- **Rien n’est envoyé avant `SaveChangesAsync`**, qui regroupe les modifications dans une transaction.
- Tant que la requête n’est pas matérialisée (`ToListAsync`, `SingleOrDefaultAsync`, `CountAsync`…), rien n’est exécuté.
- Tout ce qui est dans `Where` / `Select` doit être **traduisible en SQL**. Une méthode C# maison au milieu d’une requête provoque une erreur à l’exécution (« could not be translated »).
- Les requêtes sont **paramétrées** : pas d’injection SQL possible avec LINQ. Si vous devez écrire du SQL brut, utilisez `FromSql($"… {valeur}")` (interpolation paramétrée), jamais une concaténation de chaînes.
- Pour une transaction explicite sur plusieurs `SaveChanges` : `await using var tx = await db.Database.BeginTransactionAsync(ct); … await tx.CommitAsync(ct);`.

## Migrations

Une migration est une classe C# générée qui fait évoluer le schéma d’une version à la suivante. Elles sont dans [Persistence/Migrations](../../../src/Joignable.Infrastructure/Persistence/Migrations/).

Après avoir modifié le modèle :

```bash
dotnet ef migrations add AjoutRelations -p src/Joignable.Infrastructure -s src/Joignable.Infrastructure -o Persistence/Migrations
```

Cela produit trois choses :

| Fichier | Rôle |
| --- | --- |
| `2026…_AjoutRelations.cs` | méthodes `Up` (appliquer) et `Down` (annuler), **à relire** |
| `2026…_AjoutRelations.Designer.cs` | métadonnées, ne pas toucher |
| `JoignableDbContextModelSnapshot.cs` | état complet du modèle après migration, ne pas toucher |

Comment `dotnet ef` trouve la base : il utilise [DesignTimeDbContextFactory.cs](../../../src/Joignable.Infrastructure/Persistence/DesignTimeDbContextFactory.cs), qui construit le contexte sans démarrer l’application (base de développement locale par défaut).

Appliquer les migrations :

- **En développement**, automatiquement au démarrage (`Database:MigrateOnStartup` = `true`).
- **En production**, par un exécutable dédié lancé avec le rôle `joignable_migrator` avant la nouvelle version (voir [installation](../../installation.md)).

Autres commandes utiles :

```bash
dotnet ef migrations list -p src/Joignable.Infrastructure -s src/Joignable.Infrastructure
dotnet ef migrations remove -p src/Joignable.Infrastructure -s src/Joignable.Infrastructure      # retire la dernière, si non appliquée ailleurs
dotnet ef migrations script -p src/Joignable.Infrastructure -s src/Joignable.Infrastructure      # SQL correspondant
```

Règles :

- **Ne jamais modifier une migration déjà fusionnée** dans la branche principale : en créer une nouvelle.
- **Migrations rétrocompatibles** : ajouter d’abord (nouvelle colonne nullable), retirer plus tard, pour que l’ancienne version de l’application tourne encore pendant le déploiement.
- Les droits SQL particuliers (retrait de `UPDATE` et `DELETE` sur les journaux d’audit, contraintes `CHECK`) s’écrivent dans `Up` avec `migrationBuilder.Sql("…")`.
- L’intégration continue vérifie qu’aucune modification du modèle n’a été oubliée (`dotnet ef migrations has-pending-model-changes`).

## Rôles PostgreSQL

| Rôle | Utilisé par | Droits |
| --- | --- | --- |
| `joignable_migrator` | migrations, et l’application **en développement** | propriétaire du schéma |
| `joignable_app` | l’application en production | lecture et écriture des données, pas de modification du schéma |

Une requête qui marche en développement peut donc échouer en production si elle suppose des droits de propriétaire (créer une table, modifier une ligne de journal d’audit). C’est voulu.
