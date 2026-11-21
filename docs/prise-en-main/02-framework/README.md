# Bases du framework : .NET et ASP.NET Core

## Le vocabulaire .NET

| Terme | Ce que c’est |
| --- | --- |
| **.NET** | La plateforme : un runtime (machine virtuelle, ramasse-miettes, compilation à la volée) et une très grande bibliothèque standard. Libre, multiplateforme. Le projet cible .NET 10 (`net10.0`), version à support long (LTS). |
| **SDK** | Les outils de développement : compilateur, commande `dotnet`, gabarits. Version fixée par [global.json](../../../global.json). |
| **ASP.NET Core** | Le framework web de .NET : serveur HTTP (Kestrel), pipeline de middleware, routage, authentification, Razor Pages, MVC, API minimales. |
| **Razor Pages** | La façon d’écrire des pages HTML rendues côté serveur choisie pour Joignable. |
| **Entity Framework Core (EF Core)** | L’ORM : correspondance entre classes C# et tables PostgreSQL, requêtes LINQ traduites en SQL, migrations. |
| **NuGet** | Le gestionnaire de paquets (l’équivalent de npm ou pip). |
| **Assembly** | Le résultat de la compilation d’un projet : un fichier `.dll`. |
| **.NET Framework** | L’ancienne plateforme, uniquement Windows. À ne pas confondre : la documentation qui en parle (souvent avec `Web.config`, `Global.asax`, `System.Web`) ne s’applique pas ici. |

## Où se trouve chaque brique dans le dépôt

| Brique | Fichiers | Documentation |
| --- | --- | --- |
| Solution, projets, paquets, analyseurs | [Joignable.sln](../../../Joignable.sln), `*.csproj`, [Directory.Build.props](../../../Directory.Build.props), [Directory.Packages.props](../../../Directory.Packages.props) | [01-sdk-et-projets.md](01-sdk-et-projets.md) |
| Démarrage de l’application | [Program.cs](../../../src/Joignable.Web/Program.cs) | [02-demarrage.md](02-demarrage.md) |
| Injection de dépendances | [DependencyInjection.cs](../../../src/Joignable.Infrastructure/DependencyInjection.cs), [WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs) | [03-injection-de-dependances.md](03-injection-de-dependances.md) |
| Configuration et options | `appsettings*.json`, [CryptoOptions.cs](../../../src/Joignable.Infrastructure/Security/CryptoOptions.cs), [JoignableOptions.cs](../../../src/Joignable.Web/Infrastructure/JoignableOptions.cs) | [04-configuration-et-options.md](04-configuration-et-options.md) |
| Pipeline HTTP et middleware | `UseJoignablePipeline` dans [WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs), [SecurityHeadersMiddleware.cs](../../../src/Joignable.Web/Infrastructure/SecurityHeadersMiddleware.cs) | [05-pipeline-et-middleware.md](05-pipeline-et-middleware.md) |
| Pages | [src/Joignable.Web/Pages](../../../src/Joignable.Web/Pages/) | [06-razor-pages.md](06-razor-pages.md) |
| Authentification et autorisation | `AddAuthentication`, `AddAuthorizationBuilder` dans [WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs), [Policies.cs](../../../src/Joignable.Web/Infrastructure/Policies.cs) | [07-authentification-et-autorisation.md](07-authentification-et-autorisation.md) |
| Base de données | [src/Joignable.Infrastructure/Persistence](../../../src/Joignable.Infrastructure/Persistence/) | [08-entity-framework-core.md](08-entity-framework-core.md) |
| Journaux | [SerilogSetup.cs](../../../src/Joignable.Web/Infrastructure/SerilogSetup.cs) | [09-journalisation.md](09-journalisation.md) |
| Tests | [tests/](../../../tests/) | [10-tests.md](10-tests.md) |

## Le cycle de vie d’une requête, en une image

```text
Navigateur ──HTTPS──▶ Caddy ──HTTP──▶ Kestrel (serveur intégré à l’application)
                                        │
                                        ▼
                           Pipeline de middleware (ordre fixé dans UseJoignablePipeline)
                           en-têtes transférés → erreurs → en-têtes de sécurité → compression
                           → localisation → routage → limites de débit → authentification
                           → autorisation
                                        │
                                        ▼
                           Point de terminaison : une page Razor
                           ├─ le conteneur d’injection crée IndexModel avec ses dépendances
                           ├─ OnGet() / OnPost() s’exécute
                           └─ Index.cshtml produit le HTML, dans _Layout.cshtml
                                        │
                                        ▼
                           La réponse remonte le pipeline (compression, en-têtes) ──▶ navigateur
```

Chaque étape est détaillée dans les fichiers de ce dossier.
