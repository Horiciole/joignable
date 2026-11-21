# Démarrage de l’application

Une application ASP.NET Core est un programme console qui construit un *hôte* (serveur web, configuration, journaux, services) puis le lance. Tout se passe dans [Program.cs](../../../src/Joignable.Web/Program.cs).

## `Program.cs` ligne par ligne

```csharp
Log.Logger = SerilogSetup.CreateBootstrapLogger();
```

Un journal minimal est créé tout de suite, pour pouvoir journaliser une erreur qui surviendrait avant que la configuration soit lue.

```csharp
try
{
    var builder = WebApplication.CreateBuilder(args);
```

Le **builder** rassemble trois choses que l’on va compléter avant de démarrer :

| Propriété | Rôle | Voir |
| --- | --- | --- |
| `builder.Configuration` | sources de configuration (JSON, variables d’environnement, secrets…) | [configuration](04-configuration-et-options.md) |
| `builder.Services` | le conteneur d’injection de dépendances, à remplir | [injection de dépendances](03-injection-de-dependances.md) |
| `builder.Environment` | l’environnement courant (`Development`, `Production`…) | plus bas |

`CreateBuilder` charge déjà une configuration par défaut (voir [configuration](04-configuration-et-options.md)) et enregistre les services de base (journaux, options, serveur Kestrel).

```csharp
    builder.Configuration.AddKeyPerFile(builder.Configuration["SecretsDirectory"] ?? "/run/secrets", optional: true, reloadOnChange: false);
```

Ajoute une source de configuration : chaque fichier de `/run/secrets` (secrets Docker) devient une clé. Ainsi, le fichier `Crypto__Pepper` alimente `Crypto:Pepper`.

```csharp
    builder.Host.UseSerilog((context, services, configuration) =>
        SerilogSetup.Configure(configuration, context.Configuration, services));
```

Remplace le système de journaux par défaut par Serilog (voir [journalisation](09-journalisation.md)).

```csharp
    builder.Services.AddJoignableInfrastructure(builder.Configuration);
    builder.Services.AddJoignableWeb(builder.Configuration, builder.Environment);
```

Enregistre tous les services de l’application. Ces deux méthodes d’extension sont dans [DependencyInjection.cs](../../../src/Joignable.Infrastructure/DependencyInjection.cs) et [WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs) : c’est là qu’il faut regarder pour savoir « d’où vient » un service.

```csharp
    var app = builder.Build();
```

Fige la configuration et les services, et construit l’application. Après cette ligne, on ne peut plus enregistrer de service.

```csharp
    await app.ApplyMigrationsIfConfiguredAsync();
    app.UseJoignablePipeline();
    await app.RunAsync();
}
```

En développement, applique les migrations de base de données ; puis définit le **pipeline** de traitement des requêtes (voir [middleware](05-pipeline-et-middleware.md)) ; enfin démarre le serveur et attend l’arrêt (Ctrl+C, signal de Docker).

```csharp
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "L’application s’est arrêtée de façon inattendue");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

public partial class Program;
```

Toute erreur de démarrage est journalisée avant de quitter. La dernière ligne rend la classe `Program` publique pour les tests d’intégration (`WebApplicationFactory<Program>`).

## Deux phases à bien distinguer

| Phase | Où | Ce qu’on y fait |
| --- | --- | --- |
| **Construction** (avant `Build()`) | `AddJoignableInfrastructure`, `AddJoignableWeb` | *déclarer* des services, des options, des politiques. Rien ne s’exécute encore. |
| **Exécution** (après `Build()`) | `UseJoignablePipeline` | *ordonner* les middlewares et les points de terminaison, puis démarrer |

Les méthodes `AddXxx` enregistrent des services ; les méthodes `UseXxx` et `MapXxx` configurent le pipeline. Cette convention est universelle dans ASP.NET Core.

## Environnements

La variable `ASPNETCORE_ENVIRONMENT` fixe l’environnement :

| Valeur | Où | Effets dans Joignable |
| --- | --- | --- |
| `Development` | poste de développement (fixée par [launchSettings.json](../../../src/Joignable.Web/Properties/launchSettings.json)) | charge `appsettings.Development.json` (clés de dev, migrations au démarrage), page d’erreur détaillée, vitrine `/dev/composants` accessible |
| `Testing` | tests d’intégration ([JoignableFactory.cs](../../../tests/Joignable.Web.IntegrationTests/JoignableFactory.cs)) | configuration fournie par le test |
| `Production` | valeur par défaut si rien n’est défini (image Docker) | HSTS, page d’erreur générique, secrets lus dans `/run/secrets` |

Dans le code : `environment.IsDevelopment()`, `app.Environment.IsProduction()`, `IsEnvironment("Testing")`.

[launchSettings.json](../../../src/Joignable.Web/Properties/launchSettings.json) n’est utilisé que par `dotnet run` / `dotnet watch` sur le poste local : il fixe le port (5080) et l’environnement. Il n’a aucun effet en production.

## `dotnet watch`

`dotnet watch` relance ou met à jour l’application à chaque enregistrement. La plupart des modifications de `.cshtml`, `.css` et du corps des méthodes sont appliquées à chaud ; un changement de structure (nouvelle classe injectée, signature modifiée) déclenche un redémarrage, que `watch` propose ou fait automatiquement.
