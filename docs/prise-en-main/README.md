# Prise en main

Cette section s’adresse à quelqu’un qui sait programmer mais découvre C# et .NET. Elle part toujours du code de Joignable : chaque notion est illustrée par un fichier réel du dépôt, que l’on peut ouvrir à côté.

Elle ne remplace pas les [spécifications techniques](../specifications-techniques.md) (le *quoi* et le *pourquoi* fonctionnels) ni le guide d’[installation](../installation.md) (comment faire tourner le projet) : elle explique *comment lire et écrire* le code.

## Organisation

| Dossier | Contenu | Quand le lire |
| --- | --- | --- |
| [01-csharp](01-csharp/README.md) | Le langage : syntaxe, types, records, nullabilité, pattern matching, LINQ, async | En premier, si vous n’avez jamais écrit de C# |
| [02-framework](02-framework/README.md) | .NET et ASP.NET Core : projets, démarrage, injection de dépendances, configuration, middleware, Razor Pages, authentification, EF Core, journaux, tests | Ensuite, pour comprendre ce que fait chaque fichier de `src/Joignable.Web` et `src/Joignable.Infrastructure` |
| [03-architecture](03-architecture/README.md) | Les choix d’architecture propres à Joignable : couches, domaine pur, abstractions, sécurité par conception, serveur sans état, motifs à venir | Avant d’ajouter une fonctionnalité |
| [04-au-quotidien](04-au-quotidien/README.md) | Guide pas à pas pour ajouter une fonctionnalité, outillage et débogage, pièges courants, glossaire, ressources | Comme référence, au fil de l’eau |

## Parcours conseillé

1. Lire [01-csharp/01-bases.md](01-csharp/01-bases.md) à [01-csharp/04-pattern-matching.md](01-csharp/04-pattern-matching.md).
2. Lancer l’application (`./scripts/install-dev.sh`, puis `dotnet watch --project src/Joignable.Web`) et les tests (`dotnet test`).
3. Lire le code dans cet ordre, en vous aidant de la documentation :

| Ordre | Fichier | Ce qu’on y apprend |
| --- | --- | --- |
| 1 | [Enums.cs](../../src/Joignable.Domain/Enums/Enums.cs) | énumérations, espaces de noms |
| 2 | [AccessContext.cs](../../src/Joignable.Domain/Access/AccessContext.cs) | records, propriétés `required` et `init`, nullabilité |
| 3 | [AccessDecision.cs](../../src/Joignable.Domain/Access/AccessDecision.cs) | hiérarchie fermée de records |
| 4 | [AccessDecisionService.cs](../../src/Joignable.Domain/Access/AccessDecisionService.cs) | interface, LINQ, `switch` d’expression |
| 5 | [AccessDecisionServiceTests.cs](../../tests/Joignable.Domain.Tests/Access/AccessDecisionServiceTests.cs) | tests xUnit, expression `with` |
| 6 | [Security.cs](../../src/Joignable.Application/Abstractions/Security.cs) puis [Hashers.cs](../../src/Joignable.Infrastructure/Security/Hashers.cs) | interfaces dans Application, implémentations dans Infrastructure, constructeurs primaires |
| 7 | [DependencyInjection.cs](../../src/Joignable.Infrastructure/DependencyInjection.cs) | enregistrement des services, options |
| 8 | [Program.cs](../../src/Joignable.Web/Program.cs) puis [WebSetup.cs](../../src/Joignable.Web/Infrastructure/WebSetup.cs) | démarrage, pipeline HTTP, authentification |
| 9 | [Index.cshtml](../../src/Joignable.Web/Pages/Index.cshtml) et [Index.cshtml.cs](../../src/Joignable.Web/Pages/Index.cshtml.cs) | une page Razor et son modèle |
| 10 | [JoignableFactory.cs](../../tests/Joignable.Web.IntegrationTests/JoignableFactory.cs) | tests d’intégration sur une vraie base |

4. Lire le dossier [03-architecture](03-architecture/README.md), puis le [guide pour ajouter une fonctionnalité](04-au-quotidien/01-ajouter-une-fonctionnalite.md).

## Les cinq règles à retenir avant d’écrire du code

Elles sont détaillées plus loin, mais autant les connaître tout de suite :

1. **Les avertissements bloquent la compilation** (`TreatWarningsAsErrors`). Un `using` inutile, une chaîne comparée sans `StringComparison`, un argument public non vérifié : la compilation échoue. Voir [pièges courants](04-au-quotidien/03-pieges-courants.md).
2. **Le domaine ne dépend de rien.** `Joignable.Domain` ne connaît ni la base, ni le web, ni l’heure système. Voir [couches](03-architecture/01-couches-et-dependances.md).
3. **Toute décision d’accès à un contact passe par `IAccessDecisionService`.** Voir [domaine pur](03-architecture/02-domaine-pur.md).
4. **Jamais de numéro ni d’e-mail dans un journal, une URL ou une notification.** Voir [sécurité par conception](03-architecture/04-securite-par-conception.md).
5. **Aucun style ni script en ligne dans les pages** : la politique CSP les bloque. Voir [Razor Pages](02-framework/06-razor-pages.md).
