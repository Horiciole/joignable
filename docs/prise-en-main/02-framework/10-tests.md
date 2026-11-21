# Tests

Trois projets, trois niveaux (détails de lancement dans [installation](../../installation.md#14-tests)) :

| Projet | Niveau | Outils | Prérequis |
| --- | --- | --- | --- |
| [Joignable.Domain.Tests](../../../tests/Joignable.Domain.Tests/) | unitaire : règles, chiffrement, numéros | xUnit | aucun |
| [Joignable.Web.IntegrationTests](../../../tests/Joignable.Web.IntegrationTests/) | l’application complète sur un vrai PostgreSQL | xUnit, `WebApplicationFactory`, Testcontainers | Docker |
| [Joignable.E2E](../../../tests/Joignable.E2E/) | navigateur réel | Playwright, axe-core | application lancée |

```bash
dotnet test                                                          # tout
dotnet test tests/Joignable.Domain.Tests                             # un projet
dotnet test --filter "FullyQualifiedName~AccessDecisionServiceTests" # une classe
dotnet test --filter "DisplayName~Regle8"                            # quelques tests
```

## xUnit

Un test est une méthode publique marquée d’un attribut, dans une classe publique. Pas de classe de base à hériter.

```csharp
public sealed class AccessDecisionServiceTests
{
    private readonly AccessDecisionService _service = new();   // une nouvelle instance de la classe par test

    [Fact]                                                      // test simple
    public void Regle4_QuotaDepasse_EstRefuse()
    {
        var decision = _service.Decide(ValidContext() with { QuotaExceeded = true });

        Assert.Equal(new AccessDecision.Deny(DenyReason.QuotaExceeded), decision);
    }

    [Theory]                                                    // test paramétré
    [InlineData(UserStatus.Suspended)]
    [InlineData(UserStatus.Banned)]
    public void Regle1_DemandeurSuspenduOuBanni_EstRefuse(UserStatus status) { … }
}
```

- **xUnit crée une nouvelle instance de la classe pour chaque test** : les champs sont donc réinitialisés, pas d’état partagé par accident. Le constructeur sert de « setup », `IDisposable.Dispose` de « teardown ».
- **Assertions** courantes : `Assert.Equal(attendu, obtenu)`, `Assert.True`, `Assert.Null`, `Assert.Contains`, `Assert.Single` (renvoie l’élément), `Assert.Throws<T>(() => …)`, `await Assert.ThrowsAsync<T>(…)`.
- **Tests asynchrones** : la méthode renvoie `async Task`.
- `using Xunit;` est implicite grâce à `<Using Include="Xunit" />` dans le `.csproj`.

### Le style du projet

- Nom : `Sujet_Situation_ResultatAttendu`, en français (`Regle3_MotifAutreSansExplication_EstRefuse`).
- Structure *Arrange / Act / Assert*, séparée par des lignes vides.
- Un contexte valide de référence (`ValidContext()`), dont chaque test change **une seule** chose avec `with`. On voit ainsi exactement quelle condition provoque le résultat.
- Le service de décision a un test par ligne du tableau des spécifications §7, plus des tests de **propriétés** (« jamais une relation déjà montrée ») qui vérifient une règle sur de nombreuses étapes.

## Tests d’intégration

[JoignableFactory.cs](../../../tests/Joignable.Web.IntegrationTests/JoignableFactory.cs) démarre la vraie application en mémoire, sur une vraie base PostgreSQL jetable :

```csharp
public sealed class JoignableFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17-alpine").WithDatabase("joignable").Build();

    public async Task InitializeAsync() => await _db.StartAsync();       // démarre un conteneur Docker

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Joignable"] = _db.GetConnectionString(),
                …                                                         // clés générées pour le test
            }));
    }
}
```

- **`WebApplicationFactory<Program>`** exécute `Program.cs` avec un serveur en mémoire, sans port réseau. C’est pour elle que `Program` est rendu public.
- **Testcontainers** lance un conteneur PostgreSQL pour la durée des tests. Les migrations sont appliquées au démarrage.
- **`IAsyncLifetime`** : initialisation et nettoyage asynchrones.
- **Fixture de collection** : `[CollectionDefinition]` + `ICollectionFixture<JoignableFactory>` font partager **une seule** application et une seule base à toutes les classes marquées `[Collection(WebFixtureGroup.Name)]`. Démarrer un conteneur par test serait beaucoup trop lent.

Un test d’intégration ([FoundationTests.cs](../../../tests/Joignable.Web.IntegrationTests/FoundationTests.cs)) :

```csharp
[Collection(WebFixtureGroup.Name)]
public sealed class FoundationTests(JoignableFactory factory)            // la fixture est injectée
{
    private HttpClient Client() => factory.CreateClient(new() { AllowAutoRedirect = false });

    [Fact]
    public async Task Sante_RepondSainAvecLaBase()
    {
        var response = await Client().GetAsync(new Uri("/sante", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
```

Comme la base est partagée, **un test ne doit pas supposer qu’elle est vide** : créez vos propres données avec des identifiants uniques et cherchez-les précisément.

Pour remplacer un service (par exemple capturer les SMS envoyés au lieu de les ignorer) :

```csharp
factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
    services.AddSingleton<ISmsSender, FakeSmsSender>()));
```

Pour accéder à la base depuis un test :

```csharp
await using var scope = factory.Services.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
```

## Tests de parcours (E2E)

[HomePageTests.cs](../../../tests/Joignable.E2E/HomePageTests.cs) pilote un Chromium réel avec Playwright, à 360 × 640 et 1280 × 800 :

- vérifie le contenu par **rôle ARIA** (`GetByRole(AriaRole.Heading, …)`), comme le ferait un lecteur d’écran ;
- vérifie l’absence de défilement horizontal ;
- lance **axe-core** et exige zéro violation d’accessibilité.

Ces tests sont ignorés tant que `JOIGNABLE_E2E_BASE_URL` n’est pas définie ([E2EFactAttribute.cs](../../../tests/Joignable.E2E/E2EFactAttribute.cs)).

## Que tester, où ?

| Ce que vous écrivez | Test attendu |
| --- | --- |
| Une règle métier pure (domaine) | unitaires, un par cas, avec le contexte de référence + `with` |
| Un service d’infrastructure sans base (chiffrement, normalisation) | unitaires |
| Une page, un formulaire, une requête EF Core, un droit d’accès | intégration |
| Un en-tête de sécurité, l’absence de coordonnées dans les journaux | intégration (non-régression de sécurité) |
| Un parcours utilisateur complet, l’affichage mobile | E2E |
