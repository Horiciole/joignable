# Authentification et autorisation

Deux questions distinctes :

- **Authentification** : *qui* êtes-vous ? (lecture du cookie de session)
- **Autorisation** : avez-vous le *droit* de voir cette page ? (politiques)

Joignable n’a pas de mot de passe : on prouve la possession de son numéro par WhatsApp (jalon M2), puis un cookie prend le relais. Le détail fonctionnel est dans les [spécifications, section 5](../../specifications-techniques.md#5-authentification-et-autorisation).

## L’utilisateur : `ClaimsPrincipal`

Dans ASP.NET Core, l’utilisateur courant (`HttpContext.User`, ou `User` dans un `PageModel`) est un `ClaimsPrincipal` : un sac de **revendications** (*claims*), des paires type → valeur.

| Revendication | Exemple de valeur |
| --- | --- |
| `ClaimTypes.NameIdentifier` | l’identifiant de l’utilisateur (`Guid`) |
| `ClaimTypes.Role` | `Holder`, `Requester`, `SuperAdmin` (une revendication par rôle) |
| `JoignableClaims.IdentityVerified` | présente si la pièce d’identité est approuvée |
| `JoignableClaims.SecondFactor` | présente si le second facteur a été validé |
| `JoignableClaims.SecurityStamp` | copie du tampon de sécurité, pour couper les sessions |

Les noms propres à Joignable sont dans [Policies.cs](../../../src/Joignable.Web/Infrastructure/Policies.cs).

```csharp
User.Identity?.IsAuthenticated          // connecté ?
User.IsInRole(nameof(UserRole.Holder))  // a le rôle ?
User.FindFirstValue(ClaimTypes.NameIdentifier)
User.HasClaim(c => c.Type == JoignableClaims.IdentityVerified)
```

## Le cookie de session

Configuré dans `AddJoignableWeb` ([WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs)) :

```csharp
services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "__Host-joignable";   // préfixe __Host- : Secure, Path=/, pas de Domain
        o.Cookie.HttpOnly = true;             // inaccessible au JavaScript
        o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.LoginPath = "/connexion";           // redirection si non connecté
        o.AccessDeniedPath = "/erreur/403";   // redirection si connecté mais non autorisé
        o.ExpireTimeSpan = TimeSpan.FromDays(30);
        o.SlidingExpiration = true;
    });
```

Le contenu du cookie (les revendications) est **chiffré et signé** par la protection des données d’ASP.NET Core, dont les clés sont stockées en base (`PersistKeysToDbContext`). Ainsi, plusieurs instances de l’application peuvent lire le même cookie, et un redémarrage ne déconnecte personne.

Ouvrir une session (à écrire au jalon M2) :

```csharp
var identity = new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Role, nameof(UserRole.Holder)),
    ],
    CookieAuthenticationDefaults.AuthenticationScheme);

await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
```

et la fermer : `await HttpContext.SignOutAsync();`.

## Les politiques d’autorisation

Une **politique** est un ensemble d’exigences portant un nom :

```csharp
services.AddAuthorizationBuilder()
    .AddPolicy(Policies.RequireHolder, p => p.RequireAuthenticatedUser().RequireRole(nameof(UserRole.Holder)))
    .AddPolicy(Policies.RequireVerifiedRequester, p => p
        .RequireAuthenticatedUser()
        .RequireRole(nameof(UserRole.Requester))
        .RequireClaim(JoignableClaims.IdentityVerified))
    .AddPolicy(Policies.RequireSuperAdmin, p => p
        .RequireAuthenticatedUser()
        .RequireRole(nameof(UserRole.SuperAdmin))
        .RequireClaim(JoignableClaims.SecondFactor));
```

Elles sont appliquées **par dossier**, dans `AddRazorPages` :

```csharp
o.Conventions.AuthorizeFolder("/Profile", Policies.RequireHolder);
o.Conventions.AuthorizeFolder("/Access", Policies.RequireVerifiedRequester);
o.Conventions.AuthorizeFolder("/Admin", Policies.RequireSuperAdmin);
```

Conséquence pratique : **le dossier où vous créez une page détermine qui peut la voir.** Une page ajoutée dans `Pages/Admin/` est automatiquement réservée au super administrateur. Une page dans un dossier non listé est publique ; pour la protéger individuellement, ajoutez `[Authorize(Policy = Policies.RequireHolder)]` sur son modèle.

Comportement :

| Situation | Réponse |
| --- | --- |
| Non connecté, page protégée | redirection vers `/connexion?retour=…` |
| Connecté, mais politique non satisfaite | redirection vers `/erreur/403` |

## Autorisation sur la ressource

Une politique répond à « ce *type* d’utilisateur peut-il voir cette page ? ». Elle ne répond pas à « ce titulaire peut-il modifier *cette* relation-là ? ». Pour cela, les spécifications prévoient une vérification sur la ressource, **jamais** fondée sur un simple paramètre d’URL :

```csharp
// À ne pas faire : on fait confiance à l’id de l’URL
var relation = await db.Relations.FindAsync(id);

// À faire : on restreint à ce qui appartient à l’utilisateur connecté
var relation = await db.Relations
    .Where(r => r.Id == id && r.Profile.UserId == currentUserId)
    .SingleOrDefaultAsync(cancellationToken);
if (relation is null) return NotFound();   // 404 plutôt que 403 : ne pas révéler l’existence
```

ASP.NET Core propose aussi `IAuthorizationService` avec des gestionnaires (`AuthorizationHandler<TRequirement, TResource>`) pour centraliser ces règles ; c’est ce que les spécifications appellent « un gestionnaire dédié ».

## Pages anonymes par jeton

Les pages `/p/{jeton}` et `/i/{jeton}` sont publiques : c’est la possession du jeton (128 ou 256 bits aléatoires) qui donne accès. Elles reçoivent des en-têtes spécifiques (`noindex`, `no-store`) dans [SecurityHeadersMiddleware.cs](../../../src/Joignable.Web/Infrastructure/SecurityHeadersMiddleware.cs) et une limite de débit par IP. Seule l’empreinte du jeton est stockée en base.
