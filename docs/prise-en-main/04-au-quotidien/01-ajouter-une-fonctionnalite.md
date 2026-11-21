# Ajouter une fonctionnalité, pas à pas

Ce guide déroule l’ajout d’une fonctionnalité qui traverse toutes les couches. L’exemple est **les codes d’invitation du pilote** (table `PilotInvites`, spécifications §4 et §11) : pendant le pilote, l’inscription exige un code généré par le super administrateur ; seule son empreinte est stockée.

Les extraits sont des esquisses pour montrer *où* va chaque morceau ; adaptez-les aux spécifications au moment de les écrire.

## 0. Avant de coder

- Relire le passage concerné du [cahier des charges](../../cahier-des-charges.md) et des [spécifications](../../specifications-techniques.md).
- Créer une branche : `git switch -c invitations-pilote`.
- Vérifier que tout est vert au départ : `dotnet build && dotnet test`.

## 1. Le domaine : la règle pure (s’il y en a une)

Y a-t-il une règle métier indépendante de la technique ? Ici : « un code est utilisable s’il n’a pas servi et n’a pas expiré ».

```csharp
// src/Joignable.Domain/Invites/InvitePolicy.cs
namespace Joignable.Domain.Invites;

public enum InviteRejection { Unknown, AlreadyUsed, Expired }

public static class InvitePolicy
{
    /// <summary>Raison du refus, ou null si le code est utilisable.</summary>
    public static InviteRejection? Check(DateTimeOffset? usedAt, DateTimeOffset expiresAt, DateTimeOffset now)
    {
        if (usedAt is not null)
        {
            return InviteRejection.AlreadyUsed;
        }

        return now >= expiresAt ? InviteRejection.Expired : null;
    }
}
```

L’heure est un paramètre, pas un appel à l’horloge (voir [domaine pur](../03-architecture/02-domaine-pur.md)).

## 2. Les tests du domaine

```csharp
// tests/Joignable.Domain.Tests/Invites/InvitePolicyTests.cs
public sealed class InvitePolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 21, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CodeNeufNonExpire_EstUtilisable() =>
        Assert.Null(InvitePolicy.Check(usedAt: null, expiresAt: Now.AddDays(1), now: Now));

    [Fact]
    public void CodeDejaUtilise_EstRefuse() =>
        Assert.Equal(InviteRejection.AlreadyUsed, InvitePolicy.Check(Now.AddHours(-1), Now.AddDays(1), Now));

    [Fact]
    public void CodeExpire_EstRefuse() =>
        Assert.Equal(InviteRejection.Expired, InvitePolicy.Check(null, Now, Now));
}
```

`dotnet test tests/Joignable.Domain.Tests` : rouge, puis vert une fois la règle écrite.

## 3. L’entité et sa configuration EF Core

```csharp
// src/Joignable.Infrastructure/Persistence/Entities/PilotInvite.cs
public sealed class PilotInvite
{
    public Guid Id { get; set; }
    public byte[] CodeHash { get; set; } = [];
    public Guid CreatedBy { get; set; }
    public Guid? UsedByUserId { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

// src/Joignable.Infrastructure/Persistence/Configurations/PilotInviteConfiguration.cs
internal sealed class PilotInviteConfiguration : IEntityTypeConfiguration<PilotInvite>
{
    public void Configure(EntityTypeBuilder<PilotInvite> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PilotInvites");
        builder.HasKey(i => i.Id);
        builder.HasIndex(i => i.CodeHash).IsUnique();
    }
}
```

Dans [JoignableDbContext.cs](../../../src/Joignable.Infrastructure/Persistence/JoignableDbContext.cs) :

```csharp
public DbSet<PilotInvite> PilotInvites => Set<PilotInvite>();
```

La configuration est trouvée automatiquement par `ApplyConfigurationsFromAssembly`. Où placer l’entité (Domain ou Infrastructure) se décide selon qu’elle porte du comportement métier ; une simple structure de stockage peut rester dans Infrastructure.

## 4. La migration

```bash
docker compose -f compose.dev.yaml up -d --wait     # la base de dev doit tourner
dotnet ef migrations add PilotInvites -p src/Joignable.Infrastructure -s src/Joignable.Infrastructure -o Persistence/Migrations
```

**Relire** le fichier `…_PilotInvites.cs` généré : est-ce bien ce qu’on veut ? Elle sera appliquée au prochain `dotnet watch`.

## 5. Le service applicatif

Le cas d’usage « utiliser un code » : normaliser, calculer l’empreinte, chercher, appliquer la règle, marquer comme utilisé.

Il a besoin de la base. Deux options, selon la règle de dépendance :

- **Option simple** : placer le service dans Infrastructure (il voit le `DbContext`), derrière une interface déclarée dans Application.
- **Option plus stricte** : déclarer dans Application une petite interface d’accès aux données, implémentée dans Infrastructure.

```csharp
// src/Joignable.Application/Invites/IPilotInviteService.cs
public interface IPilotInviteService
{
    Task<InviteRejection?> RedeemAsync(string code, Guid userId, CancellationToken cancellationToken);
}

// src/Joignable.Infrastructure/Invites/PilotInviteService.cs
internal sealed class PilotInviteService(JoignableDbContext db, ISecretHasher hasher, IClock clock) : IPilotInviteService
{
    public async Task<InviteRejection?> RedeemAsync(string code, Guid userId, CancellationToken cancellationToken)
    {
        var hash = hasher.Hash(code.Trim().ToUpperInvariant());
        var invite = await db.PilotInvites.SingleOrDefaultAsync(i => i.CodeHash == hash, cancellationToken);
        if (invite is null)
        {
            return InviteRejection.Unknown;
        }

        var now = clock.UtcNow;
        var rejection = InvitePolicy.Check(invite.UsedAt, invite.ExpiresAt, now);
        if (rejection is null)
        {
            invite.UsedAt = now;
            invite.UsedByUserId = userId;
            await db.SaveChangesAsync(cancellationToken);
        }

        return rejection;
    }
}
```

## 6. L’enregistrement

Dans [DependencyInjection.cs](../../../src/Joignable.Infrastructure/DependencyInjection.cs) — **scoped**, puisqu’il utilise le `DbContext` :

```csharp
services.AddScoped<IPilotInviteService, PilotInviteService>();
```

## 7. La page

Le formulaire d’inscription (`Pages/Account/Register.cshtml`) gagne un champ « Code d’invitation », affiché seulement si `FeatureOptions.RegistrationOpen` est faux. Le modèle de page reste court :

```csharp
public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
{
    if (!ModelState.IsValid)
    {
        return Page();
    }

    // … création de l’utilisateur …

    if (!features.Value.RegistrationOpen)
    {
        var rejection = await invites.RedeemAsync(Input.InviteCode, user.Id, cancellationToken);
        if (rejection is not null)
        {
            ModelState.AddModelError("Input.InviteCode", "Ce code n’est pas valable. Vérifiez-le ou demandez-en un nouveau.");
            return Page();
        }
    }

    return RedirectToPage("/Account/VerifyPhone");
}
```

Côté vue : réutiliser les classes CSS et partiels existants (voir `/dev/composants`), un `<label>` par champ, aucun style en ligne, texte au ton de la charte. On ne dit pas *pourquoi* le code est refusé (inconnu, utilisé, expiré) pour ne pas aider à deviner des codes.

## 8. Les tests d’intégration

Dans `tests/Joignable.Web.IntegrationTests` : un utilisateur avec un code valide s’inscrit ; un code déjà utilisé est refusé ; le code n’apparaît pas en clair en base. Créez vos données avec des valeurs uniques : la base est partagée entre les tests.

## 9. Avant de pousser

```bash
dotnet build          # zéro avertissement (ils sont bloquants)
dotnet test
dotnet format --verify-no-changes
```

- [ ] Les spécifications ou le README sont-ils à mettre à jour (avancement, nouvelle configuration) ?
- [ ] Les [réflexes de revue sécurité](../03-architecture/04-securite-par-conception.md#réflexes-de-revue) sont-ils respectés ?
- [ ] La migration est-elle rétrocompatible ?

Puis commit, poussée, demande de fusion ; fusion après CI verte.
