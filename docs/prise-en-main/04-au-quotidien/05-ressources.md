# Ressources

La documentation officielle Microsoft est de bonne qualité et disponible en français (traduction automatique, parfois approximative : en cas de doute, passez en anglais en remplaçant `fr-fr` par `en-us` dans l’URL). Vérifiez toujours qu’une page concerne **ASP.NET Core** et une version récente de **.NET**, pas l’ancien .NET Framework.

## Langage C#

- [Visite guidée de C#](https://learn.microsoft.com/fr-fr/dotnet/csharp/tour-of-csharp/) : le point de départ.
- [Records](https://learn.microsoft.com/fr-fr/dotnet/csharp/fundamentals/types/records)
- [Types référence nullables](https://learn.microsoft.com/fr-fr/dotnet/csharp/nullable-references)
- [Pattern matching](https://learn.microsoft.com/fr-fr/dotnet/csharp/fundamentals/functional/pattern-matching)
- [LINQ](https://learn.microsoft.com/fr-fr/dotnet/csharp/linq/)
- [Programmation asynchrone](https://learn.microsoft.com/fr-fr/dotnet/csharp/asynchronous-programming/)
- [Nouveautés des dernières versions de C#](https://learn.microsoft.com/fr-fr/dotnet/csharp/whats-new/)
- [Conventions de codage](https://learn.microsoft.com/fr-fr/dotnet/csharp/fundamentals/coding-style/coding-conventions)

## ASP.NET Core

- [Vue d’ensemble d’ASP.NET Core](https://learn.microsoft.com/fr-fr/aspnet/core/introduction-to-aspnet-core)
- [Tutoriel Razor Pages](https://learn.microsoft.com/fr-fr/aspnet/core/tutorials/razor-pages/) : à faire en entier, c’est le meilleur moyen de prendre en main le modèle de Joignable.
- [Razor Pages](https://learn.microsoft.com/fr-fr/aspnet/core/razor-pages/) et [syntaxe Razor](https://learn.microsoft.com/fr-fr/aspnet/core/mvc/views/razor)
- [Injection de dépendances](https://learn.microsoft.com/fr-fr/aspnet/core/fundamentals/dependency-injection)
- [Configuration](https://learn.microsoft.com/fr-fr/aspnet/core/fundamentals/configuration/) et [options](https://learn.microsoft.com/fr-fr/aspnet/core/fundamentals/configuration/options)
- [Middleware](https://learn.microsoft.com/fr-fr/aspnet/core/fundamentals/middleware/)
- [Authentification par cookie](https://learn.microsoft.com/fr-fr/aspnet/core/security/authentication/cookie) et [autorisation par politiques](https://learn.microsoft.com/fr-fr/aspnet/core/security/authorization/policies)
- [Protection des données](https://learn.microsoft.com/fr-fr/aspnet/core/security/data-protection/introduction)
- [Limites de débit](https://learn.microsoft.com/fr-fr/aspnet/core/performance/rate-limit)
- [Tests d’intégration](https://learn.microsoft.com/fr-fr/aspnet/core/test/integration-tests)
- [Tâches de fond avec les services hébergés](https://learn.microsoft.com/fr-fr/aspnet/core/fundamentals/host/hosted-services)

## Entity Framework Core

- [Prise en main d’EF Core](https://learn.microsoft.com/fr-fr/ef/core/get-started/overview/first-app)
- [Migrations](https://learn.microsoft.com/fr-fr/ef/core/managing-schemas/migrations/)
- [Requêtes](https://learn.microsoft.com/fr-fr/ef/core/querying/) et [performance](https://learn.microsoft.com/fr-fr/ef/core/performance/)
- [Fournisseur Npgsql pour PostgreSQL](https://www.npgsql.org/efcore/)

## Outils et bibliothèques du projet

- [Règles d’analyse du code (CAxxxx)](https://learn.microsoft.com/fr-fr/dotnet/fundamentals/code-analysis/quality-rules/)
- [Gestion centralisée des paquets](https://learn.microsoft.com/fr-fr/nuget/consume-packages/central-package-management)
- [xUnit](https://xunit.net/)
- [Testcontainers pour .NET](https://dotnet.testcontainers.org/)
- [Playwright pour .NET](https://playwright.dev/dotnet/)
- [Serilog](https://serilog.net/)
- [libphonenumber-csharp](https://github.com/twcclegg/libphonenumber-csharp)

## Sécurité

- [OWASP Cheat Sheet Series](https://cheatsheetseries.owasp.org/), notamment les fiches *Content Security Policy*, *Cross-Site Request Forgery*, *Cryptographic Storage* et *Logging*.
- [Sécurité dans ASP.NET Core](https://learn.microsoft.com/fr-fr/aspnet/core/security/)

## Architecture

- [Architecture des applications web modernes avec ASP.NET Core](https://learn.microsoft.com/fr-fr/dotnet/architecture/modern-web-apps-azure/) (livre gratuit de Microsoft ; le chapitre sur les principes d’architecture et la *clean architecture* éclaire le découpage de Joignable).
- Mark Seemann, *Dependency Injection Principles, Practices, and Patterns* (Manning) : la référence sur l’injection de dépendances et le point d’assemblage.
- Gary Bernhardt, *Functional Core, Imperative Shell* (conférence) : l’idée derrière le service de décision pur.
