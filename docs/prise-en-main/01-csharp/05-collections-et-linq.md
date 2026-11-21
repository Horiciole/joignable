# Collections, lambdas et LINQ

## Les collections courantes

| Type | Équivalent ailleurs | Usage |
| --- | --- | --- |
| `T[]` | tableau | taille fixe : `byte[]`, `string[]` |
| `List<T>` | `ArrayList`, `list`, `Array` JS | liste modifiable |
| `Dictionary<TKey, TValue>` | `HashMap`, `dict`, `Map` | association clé → valeur |
| `HashSet<T>` | `Set` | ensemble sans doublon, test d’appartenance rapide |

Et les **interfaces** qu’on expose plutôt que les types concrets :

| Interface | Promet |
| --- | --- |
| `IEnumerable<T>` | on peut parcourir les éléments (`foreach`), rien de plus |
| `IReadOnlyCollection<T>` | parcours + `Count` |
| `IReadOnlyList<T>` | parcours + `Count` + accès par indice `[i]` |
| `ICollection<T>`, `IList<T>` | versions modifiables |

[AccessContext.cs](../../../src/Joignable.Domain/Access/AccessContext.cs) expose `IReadOnlyCollection<RelationCandidate>` : le service de décision peut compter et parcourir les relations, mais rien ne laisse penser qu’il pourrait les modifier.

## Expressions de collection

La syntaxe `[...]` crée une collection du type attendu :

```csharp
public IReadOnlyCollection<Guid> AlreadyShown { get; init; } = [];                    // vide
public Dictionary<string, string> EncryptionKeys { get; set; } = [];                   // dictionnaire vide
private static readonly CultureInfo[] Cultures = [new("fr-CM"), new("fr")];            // tableau
ValidatedRelations = [new(First, 1, RelationMode.Direct)],                            // liste d’un élément
private static readonly string[] SensitiveFragments = ["phone", "telephone", …];
```

Pour un dictionnaire non vide, on utilise un initialiseur : `new() { ["k1"] = NewKey() }` ([TestKeys.cs](../../../tests/Joignable.Domain.Tests/Security/TestKeys.cs)).

Le mot-clé `params` permet de passer un nombre variable d’arguments : `ValidContext(params RelationCandidate[] relations)` s’appelle avec zéro, un ou plusieurs `RelationCandidate`.

## Parcourir

```csharp
foreach (var name in logEvent.Properties.Keys) { … }

for (var i = 0; i < national.Length; i++) { … }

foreach (var (width, height) in new[] { (360, 640), (1280, 800) }) { … }   // déconstruction de tuples
```

## Lambdas et délégués

Une lambda est une fonction anonyme : `paramètres => corps`.

```csharp
r => !alreadyShown.Contains(r.Id)                          // un paramètre
(sp, o) => { … }                                           // plusieurs paramètres, corps en bloc
_ => new FixedWindowRateLimiterOptions { … }               // paramètre ignoré
() => Task.CompletedTask                                   // aucun paramètre
```

Le type d’une lambda est un *délégué* : `Func<T, TResult>` (renvoie une valeur), `Action<T>` (ne renvoie rien), ou un délégué nommé comme `RequestDelegate`. Les API d’ASP.NET Core en prennent partout pour la configuration : `services.AddRateLimiter(o => { … })` reçoit une `Action<RateLimiterOptions>`.

Une lambda **capture** les variables de son contexte. Dans [SecurityHeadersMiddleware.cs](../../../src/Joignable.Web/Infrastructure/SecurityHeadersMiddleware.cs), la lambda passée à `OnStarting` utilise `isTokenPage`, calculée avant.

## LINQ

LINQ (*Language Integrated Query*) est un ensemble de méthodes pour filtrer, trier et transformer des séquences. Le cœur du service de décision :

```csharp
var next = context.ValidatedRelations
    .Where(r => !alreadyShown.Contains(r.Id))   // filtrer
    .OrderBy(r => r.Priority)                    // trier
    .ThenBy(r => r.Id)                           // critère secondaire, pour un ordre déterministe
    .FirstOrDefault();                           // premier élément, ou null
```

Les méthodes les plus utiles :

| Méthode | Rôle | Équivalent JS / Python |
| --- | --- | --- |
| `Where(x => …)` | filtrer | `filter` |
| `Select(x => …)` | transformer | `map` |
| `OrderBy`, `OrderByDescending`, `ThenBy` | trier | `sort` |
| `First`, `FirstOrDefault`, `Single`, `SingleOrDefault` | un élément (les versions sans `OrDefault` lèvent une exception si rien) | `find` |
| `Any(x => …)`, `All(x => …)` | existe-t-il / tous vérifient-ils | `some`, `every` |
| `Count()` | compter | `length` |
| `ToList()`, `ToArray()`, `ToHashSet()`, `ToDictionary(...)` | matérialiser | `[...]`, `set()`, `dict()` |
| `GroupBy`, `Distinct`, `Take`, `Skip`, `Sum`, `Max` | — | — |

Exemples dans le projet :

```csharp
SensitiveFragments.Any(f => propertyName.Contains(f, StringComparison.OrdinalIgnoreCase))
o.CurrentKeyId.All(char.IsAscii)                                   // groupe de méthode au lieu d’une lambda
o.EncryptionKeys.ToDictionary(kv => kv.Key, kv => KeyMaterial.Decode(kv.Value, …), StringComparer.Ordinal)
Enumerable.Range(1, 6).Select(i => new RelationCandidate(Guid.NewGuid(), i, …)).ToArray()
```

### Exécution différée

Une requête LINQ n’est **pas exécutée** quand on l’écrit, mais quand on la parcourt ou la matérialise (`ToList`, `First`, `Count`, `foreach`…). Conséquences :

- parcourir deux fois la même requête l’exécute deux fois ;
- une requête construite sur une collection reflète l’état de la collection au moment du parcours.

Dans le doute, matérialisez avec `ToList()` ou `ToArray()`.

C’est aussi pour la performance que le service fait `context.AlreadyShown.ToHashSet()` avant la requête : `Contains` sur un `HashSet` est immédiat, alors que sur une liste il parcourt tous les éléments.

### LINQ avec EF Core

Avec Entity Framework Core, les mêmes méthodes appliquées à un `DbSet` sont **traduites en SQL** au lieu d’être exécutées en mémoire :

```csharp
var count = await db.AccessRequests
    .Where(r => r.RequesterId == userId && r.CreatedAt > since)
    .CountAsync(cancellationToken);   // une requête SELECT COUNT(*) … WHERE …
```

On utilise alors les versions asynchrones (`ToListAsync`, `FirstOrDefaultAsync`, `CountAsync`…). Voir [Entity Framework Core](../02-framework/08-entity-framework-core.md).

## `Span<T>` et plages

Le code de chiffrement manipule des octets sans copies grâce à `Span<T>`, une *vue* sur une portion de tableau :

```csharp
var nonce  = output.AsSpan(headerLength, NonceSize);             // vue sur 12 octets de `output`
var cipher = span[(headerLength + NonceSize + TagSize)..];       // de cet indice jusqu’à la fin
```

Les **plages** fonctionnent aussi sur les chaînes et les tableaux :

| Écriture | Sens |
| --- | --- |
| `s[..at]` | du début à `at` exclu |
| `s[(at + 1)..]` | de `at + 1` à la fin |
| `s[2..5]` | indices 2, 3, 4 |
| `s[^1]` | dernier élément |

Vous n’aurez besoin de `Span` que pour du code bas niveau ; dans le reste de l’application, les tableaux et listes suffisent.
