# Razor Pages

Razor Pages produit du HTML côté serveur. Chaque écran est **une page** composée de deux fichiers :

| Fichier | Rôle |
| --- | --- |
| `Xxx.cshtml` | la vue : du HTML mêlé de C# (syntaxe Razor) |
| `Xxx.cshtml.cs` | le **modèle de page** (`PageModel`) : les données à afficher et les *handlers* qui traitent les requêtes |

Exemple, la page d’accueil : [Index.cshtml](../../../src/Joignable.Web/Pages/Index.cshtml) et [Index.cshtml.cs](../../../src/Joignable.Web/Pages/Index.cshtml.cs).

## Le modèle de page

```csharp
public sealed class IndexModel(IOptionsSnapshot<FeatureOptions> features) : PageModel
{
    public bool RegistrationOpen => features.Value.RegistrationOpen;

    public void OnGet()
    {
    }
}
```

- Il hérite de `PageModel` et reçoit ses dépendances par son constructeur.
- Ses **propriétés publiques** sont accessibles dans la vue par `Model.Xxx`.
- Ses **handlers** répondent aux requêtes, par convention de nom : `OnGet`, `OnPost`, `OnGetAsync`, `OnPostAsync`, et `OnPostSupprimer` pour un bouton nommé (`asp-page-handler="Supprimer"`).

Un handler peut ne rien renvoyer (la page s’affiche) ou renvoyer un `IActionResult` :

| Retour | Effet |
| --- | --- |
| `Page()` | affiche la page |
| `RedirectToPage("/Profile/Index")` | redirection vers une autre page |
| `NotFound()`, `Forbid()`, `BadRequest()` | 404, 403, 400 |
| `LocalRedirect(url)` | redirection vérifiée vers une adresse locale (anti-redirection ouverte) |

Exemple réel, [Composants.cshtml.cs](../../../src/Joignable.Web/Pages/Dev/Composants.cshtml.cs), qui n’existe qu’en développement :

```csharp
public IActionResult OnGet() => environment.IsDevelopment() ? Page() : NotFound();
```

## Routes

Par défaut, l’URL suit le chemin du fichier sous `Pages/` : `Pages/Index.cshtml` → `/`, `Pages/Profile/Index.cshtml` → `/Profile`. Joignable utilise des URL françaises, déclarées dans la directive `@page` :

```cshtml
@page "/dev/composants"
@page "/erreur/{code:int?}"      @* paramètre de route facultatif, entier *@
@page "/p/{jeton}"
```

Les paramètres de route arrivent en paramètres du handler : `public void OnGet(int? code)` dans [Error.cshtml.cs](../../../src/Joignable.Web/Pages/Error.cshtml.cs).

La table des routes prévues est dans les [spécifications, section 3](../../specifications-techniques.md#3-structure-de-la-solution-pages-et-routes). Attention : les conventions d’autorisation (`AuthorizeFolder("/Profile", …)`) désignent le **dossier du fichier**, pas l’URL. Une page `Pages/Profile/Index.cshtml` servie sur `/profil` est bien protégée par `AuthorizeFolder("/Profile")`.

## La syntaxe Razor

```cshtml
@page
@model IndexModel
@{
    ViewData["Title"] = "Accueil";          @* bloc de code C# *@
}
<h1>Joindre les bons proches, vite.</h1>

@if (!Model.RegistrationOpen)               @* structure de contrôle *@
{
    <partial name="_Notice" model="@(("Pendant le pilote…", false))" />
}

<p>@Model.Message</p>                        @* expression : affichée, encodée en HTML *@
```

| Syntaxe | Sens |
| --- | --- |
| `@page` | ce fichier est une page (sans elle, c’est une vue partielle ou un gabarit) |
| `@model T` | type du modèle, accessible par `Model` |
| `@expression` ou `@(expression)` | affiche une valeur, **encodée en HTML** (protection contre l’injection) |
| `@{ … }` | bloc de code |
| `@if`, `@foreach`, `@switch` | structures de contrôle |
| `@* … *@` | commentaire Razor (non envoyé au navigateur) |
| `@using`, `@inject` | import, injection d’un service |

`Html.Raw(...)` désactive l’encodage : **ne jamais l’utiliser** sur une donnée venant d’un utilisateur.

## Fichiers communs

| Fichier | Rôle |
| --- | --- |
| [_ViewImports.cshtml](../../../src/Joignable.Web/Pages/_ViewImports.cshtml) | `@using` et `@addTagHelper` appliqués à toutes les pages du dossier et des sous-dossiers |
| [_ViewStart.cshtml](../../../src/Joignable.Web/Pages/_ViewStart.cshtml) | code exécuté avant chaque page : fixe le gabarit `_Layout` |
| [Shared/_Layout.cshtml](../../../src/Joignable.Web/Pages/Shared/_Layout.cshtml) | gabarit commun : `<head>`, en-tête, pied de page ; `@RenderBody()` insère la page |
| [Shared/_Notice.cshtml](../../../src/Joignable.Web/Pages/Shared/_Notice.cshtml), [_StatusPill.cshtml](../../../src/Joignable.Web/Pages/Shared/_StatusPill.cshtml), [_Logo.cshtml](../../../src/Joignable.Web/Pages/Shared/_Logo.cshtml) | **vues partielles** : composants de la charte réutilisables |

Une vue partielle (nom préfixé par `_`) reçoit son propre modèle :

```cshtml
<partial name="_StatusPill" model="RelationStatus.Validated" />
<partial name="_Notice" model="@(("Votre numéro n’est jamais affiché publiquement.", false))" />   @* tuple (texte, danger) *@
```

La vitrine [/dev/composants](../../../src/Joignable.Web/Pages/Dev/Composants.cshtml) montre tous les composants disponibles : regardez-la avant d’en créer un nouveau.

Les **sections** permettent à une page d’injecter du contenu à un endroit du gabarit : `@section Head { … }` remplit `@await RenderSectionAsync("Head", required: false)`.

## Tag helpers

Les *tag helpers* sont des attributs `asp-*` que le serveur transforme en HTML. Activés par `@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers` :

```cshtml
<link rel="stylesheet" href="~/css/site.css" asp-append-version="true">   @* ~/ = racine de wwwroot ; ajoute une empreinte *@
<a asp-page="/Profile/Index">Mon profil</a>                                @* génère le bon href *@
<form method="post">                                                       @* ajoute le jeton antifalsification *@
  <label asp-for="Input.Phone"></label>                                    @* libellé lié à la propriété *@
  <input asp-for="Input.Phone" type="tel" autocomplete="tel">              @* name, id, value, attributs de validation *@
  <span asp-validation-for="Input.Phone"></span>                           @* message d’erreur *@
</form>
```

## Formulaires : liaison, validation et redirection

Les formulaires arrivent avec le jalon M2. Le schéma attendu, conforme aux conventions des spécifications :

```csharp
public sealed class RegisterModel(IPhoneNormalizer phones) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Indiquez votre numéro.")]
        [Display(Name = "Numéro de téléphone")]
        public string Phone { get; set; } = "";
    }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();                                    // réaffiche avec les erreurs
        }

        if (!phones.TryNormalize(Input.Phone, out var e164))
        {
            ModelState.AddModelError("Input.Phone", "Ce numéro n’est pas valide.");
            return Page();
        }

        // … traitement …
        return RedirectToPage("/Account/VerifyPhone");        // Post/Redirect/Get
    }
}
```

- **`[BindProperty]`** remplit la propriété à partir des champs du formulaire, sur les requêtes POST.
- **Les annotations** (`[Required]`, `[StringLength]`, `[Range]`…) valident ; le résultat est dans `ModelState`. Les messages par défaut sont traduits par [SharedResource.resx](../../../src/Joignable.Web/Resources/SharedResource.resx).
- **Toujours revalider côté serveur**, même si le navigateur valide aussi.
- **Post/Redirect/Get** : après un POST réussi, rediriger. Un rafraîchissement de la page ne renvoie alors pas le formulaire.
- **Jeton antifalsification** : ajouté automatiquement à tout `<form method="post">` et vérifié sur chaque POST (protection CSRF). Ne le désactivez pas.
- Pour passer un message à la page suivante après redirection : propriété marquée `[TempData]`.

## Les contraintes propres à Joignable

- **Aucun style ni script en ligne** : ni attribut `style="…"`, ni `<script>…</script>`, ni `onclick="…"`. La politique CSP les bloque et un test d’intégration le vérifie. Le CSS va dans [site.css](../../../src/Joignable.Web/wwwroot/css/site.css), le JavaScript dans [site.js](../../../src/Joignable.Web/wwwroot/js/site.js) ou un fichier dédié de `wwwroot/js`.
- **Chaque page fonctionne sans JavaScript.**
- **Mobile d’abord** : la page doit tenir à 360 px de large sans défilement horizontal (vérifié par les tests de parcours).
- **Accessibilité** : un seul `<h1>`, des `<label>` sur tous les champs, un statut jamais porté par la seule couleur (voir le commentaire de `_StatusPill`). axe-core doit passer sans violation.
- **Ton** : vouvoiement chaleureux, phrases courtes, jamais alarmiste (voir la [charte](../../maquettes/charte-graphique-et-ecrans.html)).
- **Jamais de coordonnée dans une URL** : un numéro ne passe jamais en paramètre de route ni de requête.
