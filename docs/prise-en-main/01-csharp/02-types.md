# Classes, records, interfaces et énumérations

## Classes et propriétés

Une **propriété** ressemble à un champ de l’extérieur mais passe par des accesseurs. C’est la façon idiomatique d’exposer des données ; on n’écrit pas de `getX()`/`setX()`.

Exemple tiré de [CryptoOptions.cs](../../../src/Joignable.Infrastructure/Security/CryptoOptions.cs) :

```csharp
public sealed class CryptoOptions
{
    public const string SectionName = "Crypto";

    public string CurrentKeyId { get; set; } = "";                     // lecture et écriture, valeur initiale
    public Dictionary<string, string> EncryptionKeys { get; set; } = [];
}
```

Les variantes d’accesseurs :

| Écriture | Sens | Exemple dans le projet |
| --- | --- | --- |
| `{ get; set; }` | lecture et écriture | `CryptoOptions`, `FeatureOptions` (classes remplies par la configuration) |
| `{ get; private set; }` | modifiable seulement dans la classe | `ErrorModel.Title` |
| `{ get; init; }` | affectable seulement à la création de l’objet | `AccessContext.Reason` |
| `required … { get; init; }` | **doit** être affectée à la création, sinon erreur de compilation | `AccessContext.RequesterStatus` |
| `=> expression` | propriété calculée, sans stockage | `IndexModel.RegistrationOpen` |

**Initialiseur d’objet.** Les propriétés `set` ou `init` s’affectent entre accolades à la création :

```csharp
new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }
```

**`new()` sans type.** Quand le type est connu par le contexte, on peut l’omettre : `private readonly AccessDecisionService _service = new();`, ou `factory.CreateClient(new() { AllowAutoRedirect = false })`.

## Constructeurs

Constructeur classique, dans [AesGcmFieldEncryptor.cs](../../../src/Joignable.Infrastructure/Security/AesGcmFieldEncryptor.cs) :

```csharp
public sealed class AesGcmFieldEncryptor : IFieldEncryptor
{
    private readonly string _currentKeyId;

    public AesGcmFieldEncryptor(IOptions<CryptoOptions> options)
    {
        // validations…
        _currentKeyId = o.CurrentKeyId;
    }
}
```

**Constructeur primaire.** Les paramètres sont déclarés directement après le nom de la classe et sont visibles dans tout le corps. C’est la forme la plus courante dans le projet, notamment pour recevoir des services injectés :

```csharp
public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}

public sealed class HmacLookupHasher(IOptions<CryptoOptions> options) : ILookupHasher
{
    private readonly byte[] _key = KeyMaterial.Decode(options.Value.LookupKey, "Crypto:LookupKey");
    …
}
```

Attention : pour une **classe**, ces paramètres ne deviennent pas des propriétés publiques ; ce sont de simples variables capturées. Pour un **record**, c’est différent (voir plus bas).

**Appel au constructeur parent.** `JoignableDbContext(DbContextOptions<JoignableDbContext> options) : DbContext(options)` passe `options` au constructeur de `DbContext`.

## Héritage, `sealed`, `abstract`

```csharp
class Enfant : Parent, IInterface1, IInterface2   // une seule classe parente, plusieurs interfaces
```

- **`sealed`** interdit d’hériter de la classe. Le projet scelle presque toutes ses classes : c’est plus clair et un peu plus rapide. Ne retirez `sealed` que si vous avez besoin d’hériter.
- **`abstract`** : la classe ne s’instancie pas directement, elle sert de base (`AccessDecision`).
- **`virtual` / `override`** : une méthode doit être marquée `virtual` (ou `abstract`) pour être redéfinie. Exemple : `protected override void OnModelCreating(ModelBuilder modelBuilder)` dans [JoignableDbContext.cs](../../../src/Joignable.Infrastructure/Persistence/JoignableDbContext.cs).

## Interfaces

Une interface est un contrat sans état. Exemple, [IClock.cs](../../../src/Joignable.Application/Abstractions/IClock.cs) :

```csharp
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
```

Une classe l’implémente explicitement : `public sealed class SystemClock(...) : IClock`. Le reste du code ne dépend que de `IClock`, ce qui permet de substituer une fausse horloge dans un test. C’est le pilier de l’architecture du projet : voir [abstractions et composition](../03-architecture/03-abstractions-et-composition.md).

**Implémentation explicite.** Dans [JoignableFactory.cs](../../../tests/Joignable.Web.IntegrationTests/JoignableFactory.cs), `async Task IAsyncLifetime.DisposeAsync()` implémente la méthode *uniquement* quand l’objet est vu comme `IAsyncLifetime`, pour éviter un conflit avec une méthode `DisposeAsync` héritée.

## Records

Un **record** est un type pensé pour porter des données : égalité par valeur, affichage lisible, copie facile. C’est le type de choix du domaine.

### Record positionnel

```csharp
public sealed record RelationCandidate(Guid Id, int Priority, RelationMode Mode);
```

Cette ligne génère : un constructeur à trois paramètres, trois propriétés publiques `{ get; init; }`, l’égalité par valeur, `ToString()`, et la déconstruction `var (id, priority, mode) = candidate;`.

### Record nominal

[AccessContext.cs](../../../src/Joignable.Domain/Access/AccessContext.cs) déclare ses propriétés une à une, ce qui permet d’en rendre certaines obligatoires et d’autres facultatives avec une valeur par défaut :

```csharp
public sealed record AccessContext
{
    public required UserStatus RequesterStatus { get; init; }
    public AccessReason? Reason { get; init; }
    public IReadOnlyCollection<Guid> AlreadyShown { get; init; } = [];
    public int MaxContactsPerRequest { get; init; } = 3;
}

var context = new AccessContext
{
    RequesterStatus = UserStatus.Active,
    // oublier une propriété required → erreur de compilation
    …
};
```

### Égalité par valeur

Deux records sont égaux si toutes leurs propriétés le sont. C’est ce qui permet d’écrire, dans les tests :

```csharp
Assert.Equal(new AccessDecision.Deny(DenyReason.AccountSuspended), decision);
```

Avec une classe ordinaire, ce test comparerait deux références différentes et échouerait.

Attention : l’égalité d’une propriété de type collection compare les *références* des collections, pas leur contenu.

### Expression `with`

Crée une copie en changeant quelques propriétés ; l’original n’est pas modifié. Les tests s’en servent pour partir d’un contexte valide et changer une seule condition à la fois ([AccessDecisionServiceTests.cs](../../../tests/Joignable.Domain.Tests/Access/AccessDecisionServiceTests.cs)) :

```csharp
var decision = _service.Decide(ValidContext() with { IdentityApproved = false, OathAccepted = false });
```

### Quand choisir quoi

| Besoin | Type |
| --- | --- |
| Données immuables, comparées par valeur (contexte, décision, résultat) | `record` |
| Service avec dépendances et comportement | `class` |
| Options remplies par la configuration (`set` nécessaire) | `class` |
| Entité EF Core (identité par clé, suivi des modifications) | `class` |
| Petite valeur très fréquente, sans allocation | `record struct` ou `struct` (rare ici) |

## Énumérations

```csharp
public enum RelationMode { Direct, Relay }
```

Une `enum` est un ensemble de constantes nommées, stockées comme des entiers. Dans ce projet, elles sont **stockées en texte en base** : renommer une valeur casserait les données existantes, d’où l’avertissement en tête de [Enums.cs](../../../src/Joignable.Domain/Enums/Enums.cs).

Conversions utiles : `RelationMode.Direct.ToString()` → `"Direct"`, `Enum.Parse<RelationMode>("Direct")`, `nameof(UserRole.Holder)` → `"Holder"` (utilisé dans [WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs) pour les rôles).

Une variable d’énumération peut contenir une valeur non déclarée (un entier quelconque converti). C’est pourquoi le `switch` de `AccessDecisionService` garde une branche `_ => throw …`.

## Classes `partial` et déclarations vides

- **`partial`** répartit une classe sur plusieurs fichiers ou déclarations. On l’utilise surtout avec les générateurs de code : `public sealed partial class NullSmsSender` ([DevelopmentSenders.cs](../../../src/Joignable.Infrastructure/Messaging/DevelopmentSenders.cs)) laisse le générateur `LoggerMessage` écrire le corps des méthodes de journalisation (voir [07-generiques-attributs-extensions.md](07-generiques-attributs-extensions.md)).
- **`public partial class Program;`** en bas de [Program.cs](../../../src/Joignable.Web/Program.cs) : déclaration vide qui rend publique la classe générée par les instructions de niveau supérieur, pour que les tests puissent écrire `WebApplicationFactory<Program>`.
- **`public sealed class SharedResource;`** ([SharedResource.cs](../../../src/Joignable.Web/SharedResource.cs)) : classe vide servant uniquement de marqueur pour retrouver les fichiers de ressources.
