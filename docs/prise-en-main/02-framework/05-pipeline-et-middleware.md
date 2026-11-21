# Pipeline HTTP et middleware

## Le principe

Chaque requête traverse une chaîne de **middlewares**. Chacun peut agir avant d’appeler le suivant, après qu’il a répondu, ou court-circuiter la chaîne en répondant lui-même.

```text
requête ──▶ [A] ──▶ [B] ──▶ [C] ──▶ page Razor
réponse ◀── [A] ◀── [B] ◀── [C] ◀──┘
```

**L’ordre compte.** Il est fixé par l’ordre des appels `UseXxx` dans `UseJoignablePipeline` ([WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs)).

## Le pipeline de Joignable

| Ordre | Appel | Rôle | Pourquoi à cette place |
| --- | --- | --- | --- |
| 1 | `UseForwardedHeaders()` | lit `X-Forwarded-For` et `X-Forwarded-Proto` envoyés par Caddy pour connaître l’IP réelle et le schéma HTTPS | tout le reste (limites par IP, cookie `Secure`) en dépend |
| 2 | `UseExceptionHandler("/erreur")` (hors dev) | attrape les exceptions et affiche la page d’erreur | doit englober tout ce qui peut lever |
| 3 | `UseHsts()` (hors dev) | en-tête `Strict-Transport-Security` | — |
| 4 | `UseMiddleware<SecurityHeadersMiddleware>()` | CSP, `nosniff`, `no-referrer`… | s’applique à toutes les réponses, y compris les erreurs |
| 5 | `UseResponseCompression()` | Brotli / gzip | avant ce qui produit du contenu |
| 6 | `UseStatusCodePagesWithReExecute("/erreur/{0}")` | une réponse 404, 403 ou 429 sans contenu est ré-exécutée vers la page d’erreur | — |
| 7 | `UseRequestLocalization()` | culture `fr-CM` (dates, nombres, messages) | avant les pages |
| 8 | `UseRouting()` | détermine quel point de terminaison (page) correspond à l’URL | les middlewares suivants connaissent alors la page visée |
| 9 | `UseRateLimiter()` | limites de débit | après le routage, pour appliquer la limite de la page visée |
| 10 | `UseAuthentication()` | lit le cookie et reconstruit l’utilisateur (`HttpContext.User`) | avant l’autorisation |
| 11 | `UseAuthorization()` | vérifie les politiques de la page visée | après authentification et routage |
| 12 | `MapHealthChecks("/sante")`, `MapStaticAssets()`, `MapRazorPages()` | points de terminaison | à la fin |

Les méthodes `MapXxx` déclarent des **points de terminaison** (ce qui répond à une URL) ; les `UseXxx` ajoutent des **middlewares**.

## Écrire un middleware

[SecurityHeadersMiddleware.cs](../../../src/Joignable.Web/Infrastructure/SecurityHeadersMiddleware.cs) suit la forme conventionnelle : une classe qui reçoit le suivant (`RequestDelegate next`) et expose `InvokeAsync(HttpContext)`.

```csharp
internal sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;   // lu avant : une page d’erreur ré-exécutée changerait le chemin

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = ContentSecurityPolicy;
            …
            return Task.CompletedTask;
        });

        return next(context);              // passe la main au middleware suivant
    }
}
```

Deux points à noter :

- **`OnStarting`** enregistre une fonction exécutée juste avant l’envoi des en-têtes. Une fois que le corps de la réponse a commencé à partir, les en-têtes ne peuvent plus être modifiés : c’est la façon sûre de les ajouter.
- Le middleware est construit **une seule fois** (singleton). S’il a besoin d’un service scoped, il le reçoit en paramètre d’`InvokeAsync`, pas dans le constructeur.

Pour un middleware très court, on peut aussi écrire une lambda :

```csharp
app.Use(async (context, next) =>
{
    // avant
    await next(context);
    // après
});
```

## `HttpContext`

L’objet central d’une requête :

| Membre | Contenu |
| --- | --- |
| `context.Request` | méthode, chemin (`Path`), requête (`Query`), en-têtes, corps, formulaire |
| `context.Response` | code de statut, en-têtes, corps |
| `context.User` | l’utilisateur authentifié (`ClaimsPrincipal`) |
| `context.Connection.RemoteIpAddress` | adresse du client (corrigée par `UseForwardedHeaders`) |
| `context.RequestServices` | le conteneur d’injection du scope de la requête |
| `context.TraceIdentifier` | identifiant de la requête, affiché sur la page d’erreur |
| `context.RequestAborted` | `CancellationToken` annulé si le client se déconnecte |

Dans une page Razor, il est accessible par la propriété `HttpContext` du `PageModel`.

## Limites de débit

Le middleware `RateLimiter` applique des politiques nommées, déclarées dans `AddJoignableWeb` :

```csharp
o.AddPolicy(RateLimits.PublicToken, ctx => RateLimitPartition.GetFixedWindowLimiter(
    ctx.Connection.RemoteIpAddress?.ToString() ?? "inconnu",                     // clé de partition : l’IP
    _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
```

Une page s’y abonne par l’attribut `[EnableRateLimiting(RateLimits.PublicToken)]` sur son modèle, ou par convention dans `AddRazorPages`. Au-delà de la limite, la réponse est un `429`, ré-exécuté vers la page « Trop de tentatives ».

## Fichiers statiques

Les fichiers de [wwwroot](../../../src/Joignable.Web/wwwroot/) (CSS, JS, police, icônes) sont servis par `MapStaticAssets()`. Ils sont empreintés à la compilation : `asp-append-version="true"` dans [_Layout.cshtml](../../../src/Joignable.Web/Pages/Shared/_Layout.cshtml) ajoute une empreinte à l’URL, ce qui permet de les mettre en cache indéfiniment côté navigateur.
