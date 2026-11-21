# Journalisation

## `ILogger` : l’interface standard

Tout le code écrit ses journaux via l’abstraction `ILogger<T>` de .NET, reçue par injection. Le type `T` donne la *catégorie* du journal (le nom de la classe), utile pour filtrer.

```csharp
public sealed partial class NullSmsSender(ILogger<NullSmsSender> logger) : ISmsSender
```

Niveaux, du plus bavard au plus grave : `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`.

## Journaux structurés

Un message de journal est un **modèle** avec des propriétés nommées, pas une chaîne interpolée :

```csharp
logger.LogInformation("Vérification {VerificationId} expirée après {Attempts} essais", id, attempts);   // bien
logger.LogInformation($"Vérification {id} expirée après {attempts} essais");                            // à éviter
```

Avec la première forme, `VerificationId` et `Attempts` deviennent des champs du JSON produit, sur lesquels on peut chercher et filtrer. La seconde produit un texte opaque (et l’analyseur le signale).

Dans le projet, on va un cran plus loin avec le générateur `[LoggerMessage]`, plus performant (voir [générateurs de code](../01-csharp/07-generiques-attributs-extensions.md#générateurs-de-code)) :

```csharp
[LoggerMessage(Level = LogLevel.Information, Message = "SMS non envoyé (fournisseur non configuré), {Length} caractères")]
private static partial void LogSkipped(ILogger logger, int length);
```

Pour journaliser une exception, passez-la en premier argument : `logger.LogError(ex, "Échec de l’envoi de l’e-mail {OutboxId}", id);`.

## Serilog

`ILogger` n’est qu’une interface ; Serilog fait le travail derrière ([SerilogSetup.cs](../../../src/Joignable.Web/Infrastructure/SerilogSetup.cs)) :

- sortie **JSON sur la console** (`RenderedCompactJsonFormatter`), que Docker collecte ;
- niveaux réglés par la section `Serilog` de `appsettings*.json` (`Debug` en développement, `Information` en production, framework plus discret) ;
- enrichissement par `SensitivePropertyMasker`.

Pour changer le niveau d’une catégorie, sans toucher au code :

```json
"Serilog": {
  "MinimumLevel": {
    "Override": { "Microsoft.EntityFrameworkCore.Database.Command": "Information" }
  }
}
```

(utile en développement pour voir le SQL généré par EF Core).

## Règle absolue : aucune coordonnée dans les journaux

Un numéro de téléphone ou une adresse e-mail ne doit **jamais** apparaître dans un journal, ni en clair, ni dans un message d’exception.

- Journalisez des **identifiants** (`RelationId`, `UserId`) ou des **mesures** (une longueur, un nombre d’essais), jamais la valeur.
- `SensitivePropertyMasker` remplace par `***` toute propriété dont le nom contient `phone`, `email`, `numero`, `e164`… C’est un **filet de sécurité**, pas une autorisation : il ne voit pas une coordonnée glissée dans une propriété mal nommée ou dans le texte d’une exception.
- Un test d’intégration ([LogMaskingTests.cs](../../../tests/Joignable.Web.IntegrationTests/LogMaskingTests.cs)) vérifie le masquage.

[DevelopmentSenders.cs](../../../src/Joignable.Infrastructure/Messaging/DevelopmentSenders.cs) illustre la règle : le faux expéditeur de SMS journalise la *longueur* du message, pas le numéro ni le contenu.

## Lire les journaux

En développement, les journaux s’affichent dans le terminal de `dotnet watch`. En production : `docker compose logs -f app` (voir [installation](../../installation.md)). Pour une lecture plus confortable du JSON, `jq` aide :

```bash
docker compose logs app --no-log-prefix | jq -r '"\(.["@t"]) \(.["@l"] // "Information") \(.["@m"])"'
```
