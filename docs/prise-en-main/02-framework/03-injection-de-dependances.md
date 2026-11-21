# Injection de dépendances

ASP.NET Core est construit autour d’un **conteneur d’injection de dépendances** (DI). Une classe ne crée pas elle-même les objets dont elle a besoin : elle les **demande dans son constructeur**, et le conteneur les fournit.

## L’idée

Sans injection :

```csharp
public sealed class IndexModel : PageModel
{
    private readonly FeatureOptions _features = LireLaConfigurationQuelquePart();   // couplage fort, intestable
}
```

Avec injection ([Index.cshtml.cs](../../../src/Joignable.Web/Pages/Index.cshtml.cs)) :

```csharp
public sealed class IndexModel(IOptionsSnapshot<FeatureOptions> features) : PageModel
{
    public bool RegistrationOpen => features.Value.RegistrationOpen;
}
```

`IndexModel` déclare ce dont il a besoin ; quand une requête arrive sur `/`, le framework demande au conteneur de construire un `IndexModel`, qui fournit `IOptionsSnapshot<FeatureOptions>`. Le même mécanisme s’applique en cascade : si un service dépend d’autres services, le conteneur les construit d’abord.

Bénéfices :

- **Testabilité.** Dans un test, on passe à la main une fausse implémentation (horloge figée, envoi de SMS factice).
- **Remplaçabilité.** Pour passer d’un faux fournisseur SMS au vrai, on change une seule ligne d’enregistrement.
- **Architecture.** Le code métier dépend d’interfaces (`ISmsSender`) ; seul le point d’enregistrement connaît les implémentations (`NullSmsSender`). Voir [abstractions et composition](../03-architecture/03-abstractions-et-composition.md).

## Enregistrer un service

Tout se passe dans [DependencyInjection.cs](../../../src/Joignable.Infrastructure/DependencyInjection.cs) et [WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs) :

```csharp
services.AddSingleton<IClock, SystemClock>();              // interface → implémentation
services.AddSingleton<IAccessDecisionService, AccessDecisionService>();
services.AddSingleton(TimeProvider.System);                // instance déjà construite
services.AddDbContext<JoignableDbContext>((sp, o) => …);   // méthode d’extension dédiée (scoped)
```

## Durées de vie

C’est **la** notion à maîtriser :

| Durée de vie | Méthode | Une instance… | Exemples dans le projet |
| --- | --- | --- | --- |
| **Singleton** | `AddSingleton` | pour toute l’application | `IClock`, `IFieldEncryptor`, `IPhoneNormalizer`, `IAccessDecisionService` |
| **Scoped** | `AddScoped` | par requête HTTP | `JoignableDbContext` (via `AddDbContext`), `IOptionsSnapshot<T>`, les futurs services applicatifs qui utilisent la base |
| **Transient** | `AddTransient` | à chaque fois qu’on la demande | rare ; pour des objets légers sans état |

Comment choisir :

- Le service est **sans état** et thread-safe (calcul pur, chiffrement avec des clés fixes) → singleton. C’est le cas de tous les services actuels.
- Le service **utilise le `DbContext`** ou des informations de la requête (utilisateur connecté) → scoped.

### La règle d’or : pas de dépendance captive

Un service ne doit jamais dépendre d’un service à durée de vie **plus courte** que la sienne. Un singleton qui recevrait un `DbContext` le garderait pour toujours, partagé entre toutes les requêtes simultanées : données périmées et plantages. En environnement `Development`, le conteneur détecte ce cas et refuse de démarrer.

| Un… peut dépendre de… | Singleton | Scoped | Transient |
| --- | --- | --- | --- |
| **Singleton** | oui | **non** | oui (devient de fait singleton) |
| **Scoped** | oui | oui | oui |
| **Transient** | oui | oui | oui |

Si un singleton (par exemple une tâche de fond `BackgroundService`) a besoin de la base, il crée un *scope* lui-même, comme le fait `ApplyMigrationsIfConfiguredAsync` :

```csharp
await using var scope = app.Services.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();
```

## Recevoir un service

| Où | Comment |
| --- | --- |
| Service, page Razor, middleware | paramètre du constructeur (le plus courant) |
| Middleware, en plus | paramètre de `InvokeAsync(HttpContext context, IMonService service)` pour un service scoped |
| Vue `.cshtml` | `@inject IMonService Service` (à éviter : préférer passer par le modèle de page) |
| Code de démarrage | `app.Services.GetRequiredService<T>()` ou un scope, comme ci-dessus |

`GetRequiredService<T>()` lève une exception si le service n’est pas enregistré ; `GetService<T>()` renvoie `null`. N’utilisez ces méthodes qu’au démarrage : ailleurs, le constructeur est la bonne façon (le motif « localisateur de services » cache les dépendances).

## Erreurs fréquentes

| Message | Cause | Correctif |
| --- | --- | --- |
| `Unable to resolve service for type 'X' while attempting to activate 'Y'` | `X` n’est pas enregistré | ajouter `services.AddXxx<X, …>()` dans `DependencyInjection.cs` ou `WebSetup.cs` |
| `Cannot consume scoped service 'X' from singleton 'Y'` | dépendance captive | rendre `Y` scoped, ou créer un scope dans `Y` |
| `A second operation was started on this context instance` | deux requêtes simultanées sur le même `DbContext` | `await` chaque requête avant la suivante |

## Enregistrer plusieurs fois

Si une interface est enregistrée plusieurs fois, c’est **la dernière** qui gagne quand on demande `IMonService` ; demander `IEnumerable<IMonService>` les donne toutes. Les tests d’intégration utilisent ce comportement pour remplacer un service réel par un faux (`ConfigureTestServices`).
