# Les bases du langage

## Structure d’un fichier

Prenons [SystemClock.cs](../../../src/Joignable.Infrastructure/SystemClock.cs) :

```csharp
using Joignable.Application.Abstractions;   // 1. imports

namespace Joignable.Infrastructure;          // 2. espace de noms (pour tout le fichier)

public sealed class SystemClock(TimeProvider timeProvider) : IClock   // 3. un type
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}
```

1. **`using`** importe un *espace de noms* (l’équivalent d’un paquet Java ou d’un module). Ce n’est pas un import de fichier : un espace de noms peut être réparti sur plusieurs fichiers et plusieurs projets.
2. **`namespace X;`** avec un point-virgule s’applique à tout le fichier (style imposé par [.editorconfig](../../../.editorconfig)). Par convention, l’espace de noms suit le chemin du dossier : `src/Joignable.Infrastructure/Security/Hashers.cs` → `Joignable.Infrastructure.Security`.
3. Le nom du fichier n’a pas de valeur technique, mais on met un type principal par fichier, du même nom. Quelques fichiers regroupent de petits types liés ([Enums.cs](../../../src/Joignable.Domain/Enums/Enums.cs), [Policies.cs](../../../src/Joignable.Web/Infrastructure/Policies.cs)).

**Usings implicites.** Avec `<ImplicitUsings>enable</ImplicitUsings>` ([Directory.Build.props](../../../Directory.Build.props)), les espaces de noms courants (`System`, `System.Linq`, `System.Collections.Generic`, `System.Threading.Tasks`… et, dans un projet web, `Microsoft.AspNetCore.*`) sont importés partout. C’est pourquoi `Guid`, `List<T>` ou `Task` s’utilisent sans `using`.

**Pas de `Main` visible.** [Program.cs](../../../src/Joignable.Web/Program.cs) utilise les *instructions de niveau supérieur* : le code est écrit directement dans le fichier, le compilateur génère la méthode `Main` autour.

## Types de base

C# distingue deux familles :

| Famille | Comportement | Exemples |
| --- | --- | --- |
| **Types valeur** (`struct`) | copiés à l’affectation, jamais `null` sauf `int?` | `int`, `bool`, `byte`, `char`, `double`, `decimal`, `Guid`, `DateTimeOffset`, `TimeSpan`, les `enum` |
| **Types référence** (`class`) | on copie la référence, l’objet est partagé | `string`, `byte[]`, `object`, toutes les classes, les `record` |

Types que vous croiserez sans cesse dans le projet :

| Type | Usage | Exemple |
| --- | --- | --- |
| `Guid` | identifiant unique (clé primaire `uuid`) | `RelationCandidate(Guid Id, …)` |
| `DateTimeOffset` | date et heure avec décalage ; toujours en UTC ici | `IClock.UtcNow` |
| `TimeSpan` | durée | `TimeSpan.FromDays(7)` |
| `byte[]` | données binaires : chiffrés, empreintes | `byte[] Encrypt(...)` |
| `string` | texte, **immuable** | `ReasonText` |

`string` est un type référence mais se comporte comme une valeur : `==` compare le contenu, et toute « modification » crée une nouvelle chaîne. Pour construire une chaîne par morceaux, on utilise `StringBuilder` (voir [ContactMasker.cs](../../../src/Joignable.Infrastructure/Contacts/ContactMasker.cs)).

## Variables et constantes

```csharp
var isNewAccount = now - usage.AccountCreatedAt < limits.NewAccountAge;  // type déduit : bool
int count = 0;                                                            // type explicite
```

`var` ne rend pas la variable dynamique : le type est fixé à la compilation, il est juste déduit. Le projet utilise `var` dès que le type est évident.

```csharp
private const byte FormatVersion = 1;                                   // constante de compilation
private static readonly PhoneNumberUtil Util = PhoneNumberUtil.GetInstance();  // calculée une fois, au chargement
private readonly string _currentKeyId;                                  // affectée une seule fois, dans le constructeur
```

- `const` : valeur littérale connue à la compilation (nombres, chaînes).
- `static readonly` : valeur calculée une fois pour toute l’application.
- `readonly` sur un champ : ne peut plus changer après le constructeur.

## Chaînes

```csharp
$"La clé « {name} » doit faire {KeySize} octets."   // interpolation
"Host=localhost;Port=5432"                           // littéral simple
@"C:\chemin\sans\échappement"                         // chaîne verbatim
"""
Texte sur plusieurs lignes, "guillemets" compris
"""                                                   // chaîne brute
```

Les comparaisons de chaînes doivent préciser leur mode, sinon l’analyseur bloque la compilation :

```csharp
csp.Contains("default-src 'self'", StringComparison.Ordinal)
propertyName.Contains(f, StringComparison.OrdinalIgnoreCase)
```

`Ordinal` compare octet par octet (ce qu’on veut presque toujours pour des valeurs techniques) ; les variantes `CurrentCulture` tiennent compte de la langue.

## Méthodes

```csharp
public bool Verify(string secret, byte[] expectedHash)
{
    ArgumentNullException.ThrowIfNull(expectedHash);
    return CryptographicOperations.FixedTimeEquals(Hash(secret), expectedHash);
}

// Même chose en une expression :
public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
```

**Paramètres `out`.** Le motif `TryXxx` renvoie un booléen de réussite et le résultat dans un paramètre `out`, au lieu de lever une exception :

```csharp
// Déclaration (IPhoneNormalizer)
bool TryNormalize(string? input, out string e164);

// Appel
if (normalizer.TryNormalize(saisie, out var e164))
{
    // e164 est utilisable ici
}
```

C’est le même motif que `int.TryParse` ou `Dictionary.TryGetValue` (utilisé dans [AesGcmFieldEncryptor.cs](../../../src/Joignable.Infrastructure/Security/AesGcmFieldEncryptor.cs)).

**Tuples.** Pour renvoyer plusieurs valeurs sans créer de type :

```csharp
private static (string KeyId, int HeaderLength) ReadHeader(byte[] value) { … return (keyId, 2 + keyIdLength); }

var (keyId, headerLength) = ReadHeader(ciphertext);   // déconstruction
ReadHeader(ciphertext).KeyId                          // accès par nom
```

**Arguments nommés et optionnels.**

```csharp
builder.Configuration.AddKeyPerFile(path, optional: true, reloadOnChange: false);
public static IOptions<CryptoOptions> Options(string currentKeyId = "k1", …)   // valeur par défaut
```

**Fonctions locales.** Une fonction déclarée à l’intérieur d’une méthode ([JoignableFactory.cs](../../../tests/Joignable.Web.IntegrationTests/JoignableFactory.cs)) :

```csharp
static string Key() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
```

**`nameof`.** Donne le nom d’un symbole sous forme de chaîne, vérifié à la compilation : `nameof(bits)`, `nameof(UserRole.Holder)` → `"Holder"`. Si l’on renomme le symbole, la chaîne suit.

## Visibilité

| Mot-clé | Visible depuis |
| --- | --- |
| `public` | partout |
| `internal` | le même projet (assembly) uniquement |
| `protected` | la classe et ses classes dérivées |
| `private` | la classe seulement (valeur par défaut des membres) |

`internal` est très utilisé dans le projet pour cacher les détails : [KeyMaterial](../../../src/Joignable.Infrastructure/Security/KeyMaterial.cs), [WebSetup](../../../src/Joignable.Web/Infrastructure/WebSetup.cs), [SecurityHeadersMiddleware](../../../src/Joignable.Web/Infrastructure/SecurityHeadersMiddleware.cs). Les projets de test y accèdent grâce à `<InternalsVisibleTo>` dans les `.csproj`.

`static` sur un membre : il appartient au type, pas à une instance (`QuotaPolicy.WouldExceed(...)`). Une `static class` ne contient que des membres statiques et ne s’instancie pas ([QuotaPolicy](../../../src/Joignable.Domain/Access/QuotaPolicy.cs), [CameroonTime](../../../src/Joignable.Web/Infrastructure/CameroonTime.cs)).

## Conventions de nommage

| Élément | Convention | Exemple |
| --- | --- | --- |
| Types, méthodes, propriétés, constantes | `PascalCase` | `AccessDecisionService`, `Decide`, `UtcNow`, `KeySize` |
| Interfaces | `I` + `PascalCase` | `IClock`, `IFieldEncryptor` |
| Paramètres, variables locales | `camelCase` | `rowId`, `alreadyShown` |
| Champs privés | `_camelCase` | `_currentKeyId`, `_service` |
| Méthodes asynchrones | suffixe `Async` | `SendAsync`, `ApplyMigrationsIfConfiguredAsync` |
| Tests | `Sujet_Situation_Resultat` (underscores autorisés) | `Regle2_IdentiteNonApprouvee_EstRefusee` |

Le code est en anglais (noms de types et de méthodes), les commentaires, messages et noms de tests en français.

## Commentaires de documentation

```csharp
/// <summary>Horloge injectable. Toutes les heures sont en UTC.</summary>
public interface IClock
```

Les commentaires `///` sont du XML lu par l’éditeur (info-bulles) et compilés dans un fichier de documentation. Balises courantes : `<summary>`, `<param name="x">`, `<see cref="QuotaPolicy"/>`, `<paramref name="isNewProfile"/>`, `<c>code</c>`. Ils ne sont pas obligatoires (l’avertissement CS1591 est désactivé) : on les écrit quand ils apportent une information.
