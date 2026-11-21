# Génériques, attributs, méthodes d’extension et générateurs de code

## Génériques

Un type ou une méthode générique est paramétré par un ou plusieurs types, notés entre chevrons.

```csharp
List<Guid>                                   // liste de Guid
Dictionary<string, byte[]>                   // clé string, valeur byte[]
IOptions<CryptoOptions>                      // options de type CryptoOptions
ILogger<NullSmsSender>                       // journal dont la catégorie est NullSmsSender
DbSet<DataProtectionKey>                     // table de DataProtectionKey
WebApplicationFactory<Program>               // application démarrée à partir de Program
```

Méthodes génériques :

```csharp
services.AddSingleton<IClock, SystemClock>();          // « quand on demande IClock, fournir SystemClock »
sp.GetRequiredService<JoignableDbContext>();
configuration.GetSection("…").Get<ReverseProxyOptions>();
Enum.Parse<RelationMode>("Direct");
```

Déclarer un générique avec une contrainte :

```csharp
public interface IRepository<T> where T : class   // T doit être un type référence
{
    Task<T?> FindAsync(Guid id, CancellationToken cancellationToken);
}
```

Contraintes courantes : `where T : class`, `where T : struct`, `where T : new()` (constructeur sans paramètre), `where T : IMonInterface`.

Contrairement à Java, les génériques existent à l’exécution : `List<int>` et `List<string>` sont deux types distincts, et `typeof(T)` fonctionne.

## Attributs

Un attribut ajoute une métadonnée à un élément de code (classe, méthode, propriété, paramètre). Le framework la lit ensuite par réflexion ou à la compilation. Équivalent des annotations Java ou des décorateurs Python (sans exécuter de code).

| Attribut | Où | Effet |
| --- | --- | --- |
| `[Fact]`, `[Theory]`, `[InlineData(...)]` | tests | déclare un test xUnit, paramétré ou non |
| `[Collection(...)]`, `[CollectionDefinition(...)]` | tests | partage une instance de fixture entre classes de test |
| `[ResponseCache(...)]`, `[IgnoreAntiforgeryToken]` | [ErrorModel](../../../src/Joignable.Web/Pages/Error.cshtml.cs) | en-têtes de cache, désactivation du jeton antifalsification |
| `[LoggerMessage(...)]` | [DevelopmentSenders.cs](../../../src/Joignable.Infrastructure/Messaging/DevelopmentSenders.cs) | génère une méthode de journalisation optimisée |
| `[AttributeUsage(...)]` | [E2EFactAttribute.cs](../../../tests/Joignable.E2E/E2EFactAttribute.cs) | précise où un attribut personnalisé peut s’appliquer |

Viendront avec les formulaires : `[BindProperty]` (lier un champ du formulaire à une propriété), `[Required]`, `[StringLength]`, `[Display]` (validation et libellés), `[Authorize]`, `[AllowAnonymous]`.

On écrit `[Fact]` mais la classe s’appelle `FactAttribute` : le suffixe `Attribute` est implicite. Créer un attribut revient à hériter d’`Attribute` (ou d’un attribut existant) : [E2EFactAttribute](../../../tests/Joignable.E2E/E2EFactAttribute.cs) hérite de `FactAttribute` et marque le test comme ignoré si une variable d’environnement manque.

## Méthodes d’extension

Une méthode d’extension *ajoute* une méthode à un type existant, sans le modifier. On la déclare `static`, dans une classe `static`, avec `this` devant le premier paramètre :

```csharp
public static class DependencyInjection
{
    public static IServiceCollection AddJoignableInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        …
        return services;
    }
}
```

Et on l’appelle comme une méthode de l’objet :

```csharp
builder.Services.AddJoignableInfrastructure(builder.Configuration);
// équivaut à : DependencyInjection.AddJoignableInfrastructure(builder.Services, builder.Configuration);
```

Tout ASP.NET Core est construit ainsi : `AddRazorPages`, `UseRouting`, `MapHealthChecks`… sont des méthodes d’extension. LINQ aussi : `Where` et `Select` sont des extensions de `IEnumerable<T>`. Le projet suit la même convention dans [DependencyInjection.cs](../../../src/Joignable.Infrastructure/DependencyInjection.cs) et [WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs) : `AddJoignableXxx` pour enregistrer des services, `UseJoignableXxx` pour configurer le pipeline.

Pour qu’une méthode d’extension soit visible, son espace de noms doit être importé (`using`). Si l’éditeur ne trouve pas une méthode `AddXxx`, c’est souvent un `using` ou un paquet NuGet manquant.

Renvoyer `services` permet d’enchaîner les appels (*fluent API*) :

```csharp
services.AddOptions<CryptoOptions>()
    .Bind(configuration.GetSection(CryptoOptions.SectionName))
    .ValidateOnStart();
```

## Générateurs de code

Un générateur de code (*source generator*) écrit du C# pendant la compilation. Le projet en utilise un pour la journalisation :

```csharp
public sealed partial class NullSmsSender(ILogger<NullSmsSender> logger) : ISmsSender
{
    public Task SendAsync(string e164, string message, CancellationToken cancellationToken)
    {
        LogSkipped(logger, message?.Length ?? 0);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SMS non envoyé (fournisseur non configuré), {Length} caractères")]
    private static partial void LogSkipped(ILogger logger, int length);
}
```

La méthode `LogSkipped` est déclarée `partial` sans corps ; le générateur écrit le corps à partir de l’attribut. D’où le `partial` sur la classe. Le résultat est plus rapide que `logger.LogInformation(...)` et l’analyseur le recommande (règle CA1848). Pour voir le code généré, dans VS Code : *Aller à la définition* sur `LogSkipped`.

Les pages Razor (`.cshtml`) sont elles aussi transformées en classes C# à la compilation, de même que les expressions régulières marquées `[GeneratedRegex]`.
