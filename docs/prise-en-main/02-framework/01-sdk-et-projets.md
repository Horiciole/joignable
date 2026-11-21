# SDK, solution, projets et paquets

## La commande `dotnet`

Tout passe par la commande `dotnet`, lancée à la racine du dépôt :

| Commande | Effet |
| --- | --- |
| `dotnet build` | compile toute la solution (analyseurs compris) |
| `dotnet test` | compile et lance tous les tests |
| `dotnet test --filter "FullyQualifiedName~AccessDecision"` | lance seulement les tests dont le nom contient ce texte |
| `dotnet run --project src/Joignable.Web` | lance l’application |
| `dotnet watch --project src/Joignable.Web` | lance l’application et la recharge à chaque modification |
| `dotnet restore` | télécharge les paquets NuGet (fait automatiquement par `build`) |
| `dotnet tool restore` | installe les outils locaux de [dotnet-tools.json](../../../dotnet-tools.json) (`dotnet ef`, `pwsh`) |
| `dotnet ef …` | migrations EF Core (voir [08-entity-framework-core.md](08-entity-framework-core.md)) |
| `dotnet format` | applique les règles de style de [.editorconfig](../../../.editorconfig) |
| `dotnet list package --outdated` | paquets à mettre à jour |
| `dotnet clean` | supprime les sorties de compilation |

Un aide-mémoire plus complet est dans [04-au-quotidien/02-outillage-et-debogage.md](../04-au-quotidien/02-outillage-et-debogage.md).

## Solution et projets

- La **solution** [Joignable.sln](../../../Joignable.sln) regroupe les projets ; c’est ce que `dotnet build` et l’éditeur ouvrent.
- Chaque **projet** (`.csproj`) produit une assembly (`.dll`). Il compile automatiquement tous les `.cs` de son dossier et de ses sous-dossiers : on n’énumère pas les fichiers.

Un fichier projet minimal, [Joignable.Domain.csproj](../../../src/Joignable.Domain/Joignable.Domain.csproj) :

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <!-- Entités, énumérations et règles pures. Aucune dépendance externe. -->
</Project>
```

L’attribut `Sdk` choisit le type de projet :

| SDK | Projets |
| --- | --- |
| `Microsoft.NET.Sdk` | bibliothèques (Domain, Application, Infrastructure) et tests |
| `Microsoft.NET.Sdk.Web` | application web ([Joignable.Web.csproj](../../../src/Joignable.Web/Joignable.Web.csproj)) : ajoute ASP.NET Core, Razor, `wwwroot`, les usings web |

Les éléments que vous verrez dans les `.csproj` :

```xml
<ProjectReference Include="..\Joignable.Application\Joignable.Application.csproj" />   <!-- dépend d’un autre projet -->
<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" />                    <!-- dépend d’un paquet NuGet, sans version (voir plus bas) -->
<FrameworkReference Include="Microsoft.AspNetCore.App" />                               <!-- accès à ASP.NET Core depuis une bibliothèque -->
<InternalsVisibleTo Include="Joignable.Web.IntegrationTests" />                          <!-- ce projet de test voit les types internal -->
<PackageReference Include="Microsoft.EntityFrameworkCore.Design" PrivateAssets="all" /> <!-- outil de conception, non transmis aux projets dépendants -->
```

Les références de projet sont **transitives** : Web référence Infrastructure, qui référence Application, qui référence Domain ; Web voit donc les quatre. Le sens des références est la règle d’architecture principale : voir [couches et dépendances](../03-architecture/01-couches-et-dependances.md).

## Réglages communs : `Directory.Build.props`

[Directory.Build.props](../../../Directory.Build.props) est lu automatiquement par **tous** les projets situés en dessous. Il évite de répéter les mêmes réglages :

| Réglage | Effet |
| --- | --- |
| `TargetFramework` = `net10.0` | version de .NET ciblée |
| `LangVersion` = `latest` | dernière version de C# |
| `Nullable` = `enable` | analyse de nullabilité (voir [nullabilité](../01-csharp/03-nullabilite.md)) |
| `ImplicitUsings` = `enable` | usings courants implicites |
| `TreatWarningsAsErrors` = `true` | **tout avertissement fait échouer la compilation** |
| `AnalysisLevel` = `latest-recommended` | active l’ensemble recommandé des règles d’analyse (`CAxxxx`) |
| `EnforceCodeStyleInBuild` = `true` | les règles de style (`IDExxxx`) de `.editorconfig` sont vérifiées à la compilation |
| `GenerateDocumentationFile` = `true` | nécessaire pour que la règle « using inutile » (IDE0005) fonctionne à la compilation |
| `NoWarn` = `CS1591` | ne pas exiger de commentaire `///` sur chaque membre public |
| `SatelliteResourceLanguages`, `NeutralLanguage` = `fr` | ressources en français uniquement |

### Analyseurs et `.editorconfig`

Les analyseurs examinent le code pendant la compilation. Avec `TreatWarningsAsErrors`, ils sont **bloquants**. [.editorconfig](../../../.editorconfig) ajuste leur sévérité :

```ini
dotnet_diagnostic.CA1707.severity = none   # noms de tests avec underscores
dotnet_diagnostic.CA2007.severity = none   # pas de ConfigureAwait dans une app ASP.NET Core
dotnet_diagnostic.IDE0005.severity = warning
```

Les erreurs les plus fréquentes et leur correction sont listées dans les [pièges courants](../04-au-quotidien/03-pieges-courants.md). Pour connaître une règle, cherchez son code (par exemple « CA1062 ») : la documentation Microsoft explique le pourquoi et le correctif.

Les migrations EF Core, générées automatiquement, sont exclues de l’analyse (`[**/Migrations/*.cs]`).

## Versions des paquets : `Directory.Packages.props`

Le projet utilise la **gestion centralisée des paquets**. Les versions sont déclarées une seule fois dans [Directory.Packages.props](../../../Directory.Packages.props) :

```xml
<PackageVersion Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.4" />
```

et les projets référencent le paquet **sans version** :

```xml
<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" />
```

Ajouter un paquet se fait donc en deux temps : une ligne `PackageVersion` dans `Directory.Packages.props`, une ligne `PackageReference` dans le `.csproj` concerné. `dotnet add package X` fait les deux automatiquement. Dependabot ([.github/dependabot.yml](../../../.github/dependabot.yml)) propose les mises à jour.

Les paquets `Microsoft.*` d’ASP.NET Core et d’EF Core restent sur la ligne 10.0.x, alignée sur la version de .NET.

## Version du SDK et outils

- [global.json](../../../global.json) fixe le SDK : `10.0.100`, avec `rollForward: latestFeature` (toute version 10.0.x plus récente convient).
- [dotnet-tools.json](../../../dotnet-tools.json) déclare les outils locaux au dépôt, installés par `dotnet tool restore`. Ainsi tout le monde utilise la même version de `dotnet ef`.

## `bin` et `obj`

Chaque projet génère deux dossiers ignorés par Git :

- `obj/` : fichiers intermédiaires (paquets restaurés, code généré) ;
- `bin/` : résultat compilé (`bin/Debug/net10.0/…`).

En cas de comportement inexplicable après un changement de branche ou de paquet, `dotnet clean` (ou la suppression de ces dossiers) suivi de `dotnet build` règle souvent le problème.

## Configurations Debug et Release

- **Debug** (par défaut) : pas d’optimisation, débogage confortable.
- **Release** (`-c Release`) : optimisé, utilisé par l’intégration continue et l’image Docker.

À ne pas confondre avec l’**environnement** d’exécution (`Development`, `Production`, `Testing`), qui pilote la configuration chargée : voir [démarrage](02-demarrage.md).
