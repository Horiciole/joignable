# Configuration et options

## Une configuration, plusieurs sources

ASP.NET Core assemble la configuration à partir de plusieurs sources, empilées. **La dernière source qui définit une clé gagne.** Pour Joignable, dans l’ordre :

| Ordre | Source | Contenu |
| --- | --- | --- |
| 1 | [appsettings.json](../../../src/Joignable.Web/appsettings.json) | valeurs par défaut, sûres, **sans secret** (clés vides, inscription fermée) |
| 2 | [appsettings.Development.json](../../../src/Joignable.Web/appsettings.Development.json) | surcharges du développement (chaîne de connexion locale, clés publiques de dev, migrations au démarrage) — chargé seulement si l’environnement est `Development` |
| 3 | secrets utilisateur (`dotnet user-secrets`) | en développement uniquement, hors du dépôt |
| 4 | variables d’environnement | surcharges en production, `docker compose` |
| 5 | arguments de ligne de commande | rarement utilisés |
| 6 | fichiers de `/run/secrets` (`AddKeyPerFile` dans [Program.cs](../../../src/Joignable.Web/Program.cs)) | secrets Docker de production |

Les tests d’intégration ajoutent encore une source en mémoire (`AddInMemoryCollection` dans [JoignableFactory.cs](../../../tests/Joignable.Web.IntegrationTests/JoignableFactory.cs)) qui passe devant tout le reste.

## Les clés

La configuration est un arbre de clés séparées par `:` :

```json
{
  "Crypto": {
    "CurrentKeyId": "dev1",
    "EncryptionKeys": { "dev1": "lTVS6…" }
  }
}
```

donne les clés `Crypto:CurrentKeyId` et `Crypto:EncryptionKeys:dev1`.

Dans les variables d’environnement et les noms de fichiers de secrets, où `:` est interdit, on écrit **`__`** (deux tirets bas) : `Crypto__CurrentKeyId`, `ConnectionStrings__Joignable`. Les clés ne tiennent pas compte de la casse.

Lecture directe :

```csharp
configuration["SecretsDirectory"]                              // string? (null si absente)
configuration.GetValue<bool>("Database:MigrateOnStartup")      // convertie, false si absente
configuration.GetConnectionString("Joignable")                 // raccourci pour ConnectionStrings:Joignable
configuration.GetSection("ReverseProxy").Get<ReverseProxyOptions>()
```

## Le motif « options »

Plutôt que de lire des chaînes un peu partout, on lie une section à une classe fortement typée. [CryptoOptions.cs](../../../src/Joignable.Infrastructure/Security/CryptoOptions.cs) :

```csharp
public sealed class CryptoOptions
{
    public const string SectionName = "Crypto";
    public string CurrentKeyId { get; set; } = "";
    public Dictionary<string, string> EncryptionKeys { get; set; } = [];
    public string LookupKey { get; set; } = "";
    public string Pepper { get; set; } = "";
}
```

Enregistrement, dans [DependencyInjection.cs](../../../src/Joignable.Infrastructure/DependencyInjection.cs) :

```csharp
services.AddOptions<CryptoOptions>()
    .Bind(configuration.GetSection(CryptoOptions.SectionName))
    .ValidateOnStart();
```

ou, en plus court, dans [WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs) :

```csharp
services.Configure<FeatureOptions>(configuration.GetSection(FeatureOptions.SectionName));
```

Utilisation, en injectant l’une de ces trois interfaces :

| Interface | Durée de vie | Valeur | Usage |
| --- | --- | --- | --- |
| `IOptions<T>` | singleton | lue une fois au premier accès | réglages fixes : clés de chiffrement ([AesGcmFieldEncryptor](../../../src/Joignable.Infrastructure/Security/AesGcmFieldEncryptor.cs), [Hashers](../../../src/Joignable.Infrastructure/Security/Hashers.cs)) |
| `IOptionsSnapshot<T>` | scoped | relue à chaque requête | interrupteurs qui peuvent changer sans redémarrage ([IndexModel](../../../src/Joignable.Web/Pages/Index.cshtml.cs) et `FeatureOptions`) |
| `IOptionsMonitor<T>` | singleton | toujours à jour, avec notification de changement | services singleton qui veulent la dernière valeur |

On lit la valeur avec `.Value` (ou `.CurrentValue` pour `IOptionsMonitor`).

**Validation.** Les classes de Joignable valident leurs options dans le constructeur du service qui les utilise (par exemple « la clé doit faire 32 octets »). `ValidateOnStart()` force cette construction au démarrage : une clé manquante empêche l’application de démarrer, au lieu de planter à la première requête. On peut aussi valider avec `.Validate(o => …, "message")` ou des attributs `[Required]` et `.ValidateDataAnnotations()`.

## Secrets

**Jamais de secret dans `appsettings.json` ni dans le dépôt.** Les clés de [appsettings.Development.json](../../../src/Joignable.Web/appsettings.Development.json) sont publiques et réservées au développement, comme le dit le commentaire en tête du fichier.

| Environnement | Où mettre un secret |
| --- | --- |
| Développement | `appsettings.Development.json` pour les valeurs de dev partagées ; `dotnet user-secrets set "Clé" "valeur" --project src/Joignable.Web` pour une valeur personnelle |
| Tests | générés à la volée ([JoignableFactory.cs](../../../tests/Joignable.Web.IntegrationTests/JoignableFactory.cs), [TestKeys.cs](../../../tests/Joignable.Domain.Tests/Security/TestKeys.cs)) |
| Production | fichiers de secrets Docker dans `deploy/secrets/`, montés dans `/run/secrets` (voir [installation](../../installation.md) et [deploy/secrets/README.md](../../../deploy/secrets/README.md)) |

## Ajouter un réglage : la recette

1. Ajouter la propriété à la classe d’options (ou créer la classe, avec sa constante `SectionName`).
2. Ajouter la clé, avec une valeur par défaut sûre, dans [appsettings.json](../../../src/Joignable.Web/appsettings.json).
3. Si besoin, surcharger dans `appsettings.Development.json`.
4. Enregistrer la classe (`AddOptions<T>().Bind(...)` ou `Configure<T>(...)`) si elle est nouvelle.
5. Injecter `IOptions<T>` ou `IOptionsSnapshot<T>` là où on en a besoin.
6. Si c’est un secret de production, le documenter dans [installation.md](../../installation.md) et `deploy/secrets/README.md`.
