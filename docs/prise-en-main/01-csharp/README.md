# Bases de C#

C# est un langage à typage statique, orienté objet avec une forte dose de fonctionnel, compilé vers un code intermédiaire exécuté par le runtime .NET. Le projet utilise la dernière version du langage (`<LangVersion>latest</LangVersion>`, C# 14 avec .NET 10).

| Fichier | Contenu |
| --- | --- |
| [01-bases.md](01-bases.md) | structure d’un fichier, types de base, variables, méthodes, visibilité, conventions de nommage |
| [02-types.md](02-types.md) | classes, propriétés, constructeurs (dont primaires), records, interfaces, énumérations |
| [03-nullabilite.md](03-nullabilite.md) | types référence nullables, opérateurs `?`, `??`, `?.`, `!`, vérification des arguments |
| [04-pattern-matching.md](04-pattern-matching.md) | `switch` d’expression, motifs, hiérarchies fermées |
| [05-collections-et-linq.md](05-collections-et-linq.md) | tableaux, listes, dictionnaires, expressions de collection, lambdas, LINQ, `Span` |
| [06-async-exceptions-ressources.md](06-async-exceptions-ressources.md) | `Task`, `async`/`await`, annulation, exceptions, `using` |
| [07-generiques-attributs-extensions.md](07-generiques-attributs-extensions.md) | génériques, attributs, méthodes d’extension, générateurs de code |

## Si vous venez d’un autre langage

| Vous connaissez | En C# |
| --- | --- |
| Java | Très proche. Différences notables : propriétés (`{ get; set; }`) au lieu de getters/setters, `var` partout, `record`, nullabilité vérifiée par le compilateur, LINQ au lieu des streams, `async`/`await` natif, pas d’exceptions vérifiées (`throws`). |
| TypeScript | Même famille d’idées (C# et TypeScript ont le même concepteur principal). Mais le typage est *nominal* et vérifié à l’exécution : un objet doit vraiment être de la classe attendue, pas seulement en avoir la forme. `async`/`await` fonctionne de la même façon. |
| Python | Tout est typé et compilé ; l’indentation ne compte pas, les accolades oui. LINQ joue le rôle des compréhensions de liste. Les `record` ressemblent aux `dataclass(frozen=True)`. |
| Go | Les interfaces doivent être déclarées explicitement par la classe (`class X : IMonInterface`). Les erreurs passent par des exceptions, sauf le motif `TryXxx(out ...)`. |

## Lire du C# : les signes à connaître

| Signe | Sens | Exemple dans le projet |
| --- | --- | --- |
| `=>` | corps d’une méthode ou propriété en une expression, ou lambda | `public DateTimeOffset UtcNow => timeProvider.GetUtcNow();` |
| `?` après un type | peut être `null` | `string? ReasonText` |
| `??`, `??=` | valeur de repli si `null` | `?? DevelopmentConnection` |
| `?.` | accès seulement si non `null` | `Activity.Current?.Id` |
| `!` après une expression | « je garantis que ce n’est pas `null` » | `GetEnvironmentVariable(...)!` |
| `[]` | collection vide ou littérale | `AlreadyShown { get; init; } = [];` |
| `$"..."` | chaîne interpolée | `$"Mode de relation inconnu : {next.Mode}"` |
| `@` en tête de ligne | code C# dans une page Razor (`.cshtml`) | `@model IndexModel` |
| `///` | commentaire de documentation XML | `/// <summary>…</summary>` |
| `[Xxx]` au-dessus d’un élément | attribut | `[Fact]`, `[LoggerMessage(...)]` |
