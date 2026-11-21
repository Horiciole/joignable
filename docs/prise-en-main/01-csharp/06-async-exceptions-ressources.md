# Asynchronisme, exceptions et ressources

## `async` et `await`

Un serveur web passe l’essentiel de son temps à attendre : la base, le réseau, un fichier. Le code asynchrone libère le fil d’exécution pendant ces attentes pour qu’il serve d’autres requêtes.

```csharp
public interface ISmsSender
{
    Task SendAsync(string e164, string message, CancellationToken cancellationToken);
}
```

- **`Task`** représente une opération en cours qui se terminera plus tard (une *promesse* en JavaScript). **`Task<T>`** se termine avec un résultat de type `T`.
- **`async`** sur une méthode autorise `await` à l’intérieur.
- **`await`** suspend la méthode jusqu’à la fin de la tâche, sans bloquer le fil.

```csharp
public async Task Sante_RepondSainAvecLaBase()
{
    var response = await Client().GetAsync(new Uri("/sante", UriKind.Relative));
    Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
}
```

[Program.cs](../../../src/Joignable.Web/Program.cs) est lui-même asynchrone : `await app.RunAsync();` au niveau supérieur.

### Règles pratiques

- **Asynchrone de bout en bout.** Une méthode qui appelle du code asynchrone devient elle-même `async` et renvoie `Task`. Ne bloquez jamais avec `.Result` ou `.Wait()` : risque d’interblocage et de saturation du serveur.
- **Suffixe `Async`** sur le nom des méthodes qui renvoient une `Task`.
- **Pas d’`async void`**, sauf pour les gestionnaires d’événements : les exceptions y sont perdues.
- **Pas de `ConfigureAwait(false)`** dans ce projet : inutile dans une application ASP.NET Core (règle CA2007 désactivée dans [.editorconfig](../../../.editorconfig)).
- Si une méthode doit renvoyer une `Task` mais n’a rien d’asynchrone à faire, elle renvoie `Task.CompletedTask` (ou `Task.FromResult(valeur)`) sans `async`, comme [NullSmsSender](../../../src/Joignable.Infrastructure/Messaging/DevelopmentSenders.cs).

### Annulation : `CancellationToken`

Un `CancellationToken` signale qu’on peut abandonner le travail : le client a fermé la page, l’application s’arrête. Toute méthode asynchrone d’E/S du projet en accepte un et le **transmet** aux appels qu’elle fait :

```csharp
public async Task<int> CountRecentAsync(Guid userId, CancellationToken cancellationToken)
{
    return await db.AccessRequests.CountAsync(r => r.RequesterId == userId, cancellationToken);
}
```

Dans une page Razor, ASP.NET Core fournit le jeton de la requête : ajoutez simplement un paramètre `CancellationToken cancellationToken` au handler (`OnGetAsync`, `OnPostAsync`).

### Plusieurs tâches à la fois

```csharp
await Task.WhenAll(tache1, tache2);   // attend les deux, lancées en parallèle
```

Attention : un `DbContext` d’EF Core ne supporte pas deux requêtes simultanées. N’utilisez pas `WhenAll` sur des requêtes du même contexte.

## Exceptions

C# n’a pas d’exceptions vérifiées : aucune signature ne déclare ce qu’elle peut lever.

```csharp
try
{
    key = Convert.FromBase64String(base64);
}
catch (FormatException ex)
{
    throw new InvalidOperationException($"La clé « {name} » n’est pas du base64 valide.", ex);   // ex devient InnerException
}
```

Points notables :

- **`throw;`** seul, dans un `catch`, relance l’exception d’origine en conservant sa pile d’appels. `throw ex;` la tronquerait.
- **Filtre `when`** : n’attrape que si la condition est vraie, sans dérouler la pile sinon. Dans [Program.cs](../../../src/Joignable.Web/Program.cs) : `catch (Exception ex) when (ex is not HostAbortedException)` (cette exception est normale quand l’outil `dotnet ef` arrête l’hôte).
- **`finally`** s’exécute toujours, exception ou non. [AesGcmFieldEncryptor.cs](../../../src/Joignable.Infrastructure/Security/AesGcmFieldEncryptor.cs) s’en sert pour effacer de la mémoire le texte déchiffré.

Exceptions que le projet lève, et quand :

| Exception | Quand |
| --- | --- |
| `ArgumentNullException`, `ArgumentException`, `ArgumentOutOfRangeException` | l’appelant a passé un argument invalide (bogue de l’appelant) |
| `InvalidOperationException` | configuration manquante ou état impossible |
| `CryptographicException` | valeur chiffrée invalide ou falsifiée |

**Exceptions ou valeurs de retour ?** Les exceptions servent aux situations anormales. Un refus d’accès, un numéro invalide saisi par un utilisateur ou un code expiré sont des cas *prévus* : ils se modélisent par une valeur de retour (`AccessDecision.Deny`, `TryNormalize` qui renvoie `false`), jamais par une exception.

## Libérer les ressources : `using`

Certains objets tiennent une ressource à libérer explicitement (connexion, fichier, clé en mémoire) : ils implémentent `IDisposable` (méthode `Dispose()`) ou `IAsyncDisposable` (`DisposeAsync()`).

```csharp
using var aes = new AesGcm(_keys[_currentKeyId], TagSize);   // Dispose() à la fin du bloc englobant
aes.Encrypt(…);

await using var scope = app.Services.CreateAsyncScope();     // DisposeAsync() à la fin du bloc
using var playwright = await Playwright.CreateAsync();
```

`using var` libère la ressource à la sortie du bloc `{ }` où elle est déclarée, même en cas d’exception. C’est l’équivalent du `try-with-resources` de Java ou du `with` de Python.

Vous n’avez **pas** à libérer les services obtenus par injection de dépendances (dont le `DbContext`) : le conteneur s’en charge à la fin de la requête.
