# Nullabilité

Le projet active les **types référence nullables** (`<Nullable>enable</Nullable>`). Le compilateur suit alors, pour chaque variable de type référence, si elle peut valoir `null`, et signale toute utilisation risquée. Comme les avertissements bloquent la compilation, une erreur de nullabilité empêche de compiler.

## Le principe

```csharp
string  nom;      // ne doit jamais être null
string? surnom;   // peut être null
```

Le `?` ne change rien à l’exécution pour un type référence : c’est une annotation que le compilateur vérifie. Pour un type valeur, en revanche, `int?` (ou `Nullable<int>`) est un vrai type différent, qui ajoute la possibilité `null`.

Exemples dans [AccessContext.cs](../../../src/Joignable.Domain/Access/AccessContext.cs) :

```csharp
public AccessReason? Reason { get; init; }   // enum nullable : le demandeur n’a peut-être rien choisi
public string? ReasonText { get; init; }     // texte facultatif
```

Le compilateur refusera `context.ReasonText.Length` sans vérification préalable.

## Les opérateurs

| Opérateur | Sens | Exemple |
| --- | --- | --- |
| `x?.Membre` | `null` si `x` est `null`, sinon accède au membre | `Activity.Current?.Id` |
| `x ?? y` | `x` s’il n’est pas `null`, sinon `y` | `Environment.GetEnvironmentVariable("…") ?? DevelopmentConnection` |
| `x ??= y` | affecte `y` à `x` seulement si `x` est `null` | `(toMask ??= []).Add(name);` |
| `x!` | « je sais que ce n’est pas `null` » : fait taire le compilateur | `Environment.GetEnvironmentVariable(BaseUrlVariable)!` |
| `is null` / `is not null` | test de nullité (préféré à `== null`) | `if (next is null)` |

Les opérateurs se combinent : `ctx.Connection.RemoteIpAddress?.ToString() ?? "inconnu"` ([WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs)).

L’opérateur `!` est à utiliser avec parcimonie : il n’ajoute aucune vérification, il supprime seulement l’avertissement. Dans [E2EFactAttribute.cs](../../../tests/Joignable.E2E/E2EFactAttribute.cs), il est justifié parce que le test est ignoré quand la variable n’est pas définie.

## Le compilateur suit le flux

Après un test, le compilateur sait que la valeur n’est plus `null` :

```csharp
var next = context.ValidatedRelations.Where(…).FirstOrDefault();   // RelationCandidate?

if (next is null)
{
    return new AccessDecision.Deny(DenyReason.NoContact);
}

return next.Mode switch { … };   // ici next est non null, aucun avertissement
```

Même chose avec `string.IsNullOrWhiteSpace(x)` ou `ArgumentException.ThrowIfNullOrEmpty(x)` : ces méthodes portent des annotations qui informent le compilateur.

## Vérifier les arguments publics

Les annotations ne protègent que le code compilé avec elles. Une méthode publique peut toujours recevoir `null` (depuis un test, par réflexion, depuis un code sans annotations). Les analyseurs demandent donc de vérifier les arguments des méthodes publiques, d’où ces lignes en tête de nombreuses méthodes :

```csharp
ArgumentNullException.ThrowIfNull(context);                     // lève si null
ArgumentException.ThrowIfNullOrEmpty(column);                   // lève si null ou ""
ArgumentOutOfRangeException.ThrowIfLessThan(length, 4);         // lève si < 4
```

Ces « assistants de levée » remplacent le traditionnel `if (x == null) throw new ArgumentNullException(nameof(x));` et remplissent automatiquement le nom du paramètre.

## Valeurs initiales

Une propriété non nullable doit avoir une valeur à la fin du constructeur, sinon le compilateur proteste. Trois façons de le satisfaire :

```csharp
public string CurrentKeyId { get; set; } = "";                  // valeur par défaut
public required UserStatus RequesterStatus { get; init; }       // affectation imposée à l’appelant
public string? RequestId { get; private set; }                  // accepter null
```

Le projet préfère des valeurs par défaut vides (`""`, `[]`) à `null` pour les options et collections : moins de cas à traiter.

## Méthodes renvoyant peut-être `null`

- `FirstOrDefault()`, `SingleOrDefault()` (LINQ) : `null` si rien ne correspond (pour un type référence).
- `configuration.GetConnectionString("…")` : `null` si absente, d’où le test explicite dans [DependencyInjection.cs](../../../src/Joignable.Infrastructure/DependencyInjection.cs).
- `section.Get<T>()` : `null` si la section est vide, d’où `?? new()` dans [WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs).
- `dictionnaire[clé]` lève une exception si la clé manque ; `TryGetValue` est la version sûre.
