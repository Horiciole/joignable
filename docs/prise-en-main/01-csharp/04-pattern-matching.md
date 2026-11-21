# Pattern matching et `switch`

Le *pattern matching* teste la forme d’une valeur (son type, ses propriétés, une constante) et en extrait des données au passage. On le rencontre avec `is` et avec les `switch`.

## `switch` d’expression

C’est la forme la plus utilisée dans le projet. Elle renvoie une valeur et le compilateur vérifie que tous les cas sont couverts.

[AccessDecisionService.cs](../../../src/Joignable.Domain/Access/AccessDecisionService.cs) :

```csharp
return next.Mode switch
{
    RelationMode.Direct => new AccessDecision.RevealOne(next.Id),
    RelationMode.Relay  => new AccessDecision.Relay(next.Id),
    _ => throw new InvalidOperationException($"Mode de relation inconnu : {next.Mode}"),
};
```

- Chaque branche s’écrit `motif => résultat`, séparée par des virgules.
- `_` est le motif « tout le reste ».
- `throw` est autorisé comme expression dans une branche.

Avec `null` et des conditions :

```csharp
private static bool HasValidReason(AccessContext context) => context.Reason switch
{
    null => false,
    AccessReason.Other => !string.IsNullOrWhiteSpace(context.ReasonText),
    _ => true,
};
```

Renvoyer un tuple, dans une vue Razor ([_StatusPill.cshtml](../../../src/Joignable.Web/Pages/Shared/_StatusPill.cshtml)) :

```csharp
var (css, label) = Model switch
{
    RelationStatus.Validated => ("status--ok", "Validée"),
    RelationStatus.Pending   => ("status--pending", "En attente"),
    RelationStatus.Refused   => ("status--refused", "Refusée"),
    _                        => ("status--neutral", "Retirée"),
};
```

## Motifs de type

On teste le type d’un objet et on le nomme dans la foulée. Dans [AccessDecisionServiceTests.cs](../../../tests/Joignable.Domain.Tests/Access/AccessDecisionServiceTests.cs) :

```csharp
var id = decision switch
{
    AccessDecision.RevealOne r => r.RelationId,
    AccessDecision.Relay r     => r.RelationId,
    _ => (Guid?)null,
};
```

`AccessDecision.RevealOne r` signifie : « si `decision` est un `RevealOne`, appelle-le `r` ». Voilà comment on exploite le résultat du service de décision :

```csharp
switch (decision)
{
    case AccessDecision.Deny deny:
        // afficher un message selon deny.Reason
        break;
    case AccessDecision.Relay relay:
        // notifier la relation relay.RelationId
        break;
    case AccessDecision.RevealOne reveal:
        // journaliser, puis déchiffrer le numéro de reveal.RelationId
        break;
}
```

Les records positionnels se déconstruisent aussi : `case AccessDecision.Deny(var reason):`.

## `is`

```csharp
if (next is null) …
if (decision is AccessDecision.Deny { Reason: DenyReason.QuotaExceeded }) …   // motif de propriété
if (ViewData["Title"] is string t) …                                           // test de type + variable
catch (Exception ex) when (ex is not HostAbortedException)                      // négation
```

La ligne de [_Layout.cshtml](../../../src/Joignable.Web/Pages/Shared/_Layout.cshtml) `ViewData["Title"] is string t ? $"{t} · joignable" : "joignable"` combine les deux : si la valeur (de type `object?`) est une chaîne, on l’utilise sous le nom `t`.

Autres motifs utiles :

| Motif | Exemple |
| --- | --- |
| relationnel | `x is > 0 and <= 10` |
| logique | `status is UserStatus.Suspended or UserStatus.Banned` |
| propriété | `ctx is { IdentityApproved: true, OathAccepted: true }` |
| liste | `args is [var premier, ..]` |

## `switch` instruction

La forme classique existe toujours ; elle exécute des instructions au lieu de renvoyer une valeur. Chaque `case` se termine par `break` (pas de passage implicite au cas suivant). Voir [Error.cshtml.cs](../../../src/Joignable.Web/Pages/Error.cshtml.cs).

## Hiérarchie fermée : l’« union » `AccessDecision`

C# n’a pas encore d’unions discriminées natives (comme les `enum` de Rust ou les types somme de TypeScript). Le projet les simule dans [AccessDecision.cs](../../../src/Joignable.Domain/Access/AccessDecision.cs) :

```csharp
public abstract record AccessDecision
{
    private AccessDecision() { }   // personne d’autre ne peut hériter

    public sealed record Deny(DenyReason Reason) : AccessDecision;
    public sealed record Relay(Guid RelationId) : AccessDecision;
    public sealed record RevealOne(Guid RelationId) : AccessDecision;
}
```

- Le constructeur privé n’est accessible qu’aux types *imbriqués* : seuls `Deny`, `Relay` et `RevealOne` peuvent dériver de `AccessDecision`.
- Chaque cas est `sealed` : la liste est close.
- Chaque cas porte exactement les données qui lui sont utiles : un refus a une raison, une révélation a un identifiant de relation.

L’intérêt par rapport à un objet unique avec des champs facultatifs : il est impossible de construire une décision incohérente (« révélation sans relation », « refus avec deux relations »), et le type dit clairement qu’**une décision ne révèle jamais plus d’un contact**.

Le compilateur ne sait pas encore prouver qu’un `switch` sur cette hiérarchie est exhaustif : gardez une branche `_` ou un `default` qui lève une exception.
