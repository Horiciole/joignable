# Motifs à venir

Les jalons M2 à M5 introduiront plusieurs motifs de conception décrits dans les [spécifications](../../specifications-techniques.md). Les connaître à l’avance aide à lire les spécifications et à écrire le code au bon endroit.

## Service de révélation : « décider, journaliser, puis agir »

Le seul chemin vers un numéro en clair (spécifications §7) :

```csharp
public async Task<RevealResult> RevealAsync(RevealRequest request, CancellationToken ct)
{
    var context = await BuildContextAsync(request, ct);       // charge les faits depuis la base
    var decision = accessDecisionService.Decide(context);     // domaine pur

    if (decision is not AccessDecision.RevealOne reveal)
    {
        return …;                                              // Deny ou Relay : traités à part
    }

    await using var tx = await db.Database.BeginTransactionAsync(ct);
    await accessLog.AppendAsync(…, ct);                        // 1. journal, AVANT toute révélation
    await tx.CommitAsync(ct);                                  //    si ça échoue, on s’arrête là

    var relation = await db.Relations.SingleAsync(r => r.Id == reveal.RelationId, ct);
    var phone = encryptor.Decrypt(relation.PhoneEnc!, relation.Id, nameof(Relation.PhoneEnc));   // 2. déchiffrer
    await notifications.NotifyHolderAsync(…, ct);              // 3. prévenir le titulaire, sans numéro
    return new RevealResult.Shown(phone);                      // 4. la page répond en no-store
}
```

L’ordre est la garantie : **pas de journal, pas de numéro**. Un test de propriété vérifie qu’aucune révélation n’a lieu sans ligne de journal.

## Journal d’audit chaîné, en ajout seul

Les tables `AccessLog` et `AdminAuditLog` (spécifications §8) :

- **ajout seul** : le rôle PostgreSQL de l’application n’a que `INSERT` et `SELECT` ; une migration lui retire `UPDATE` et `DELETE` ;
- **chaîne d’empreintes** : chaque ligne contient l’empreinte de la précédente, `RowHash = SHA-256(PrevHash || contenu canonique)`. Modifier ou supprimer une ligne casse la chaîne, ce qu’une tâche hebdomadaire détecte ;
- **verrou consultatif** (`pg_advisory_xact_lock`) pendant l’ajout, pour que deux ajouts simultanés ne lisent pas la même « dernière ligne ».

Le « contenu canonique » doit être sérialisé de façon strictement identique à l’écriture et à la vérification (ordre des champs, format des dates, culture invariante).

## Outbox : envoyer sans perdre

Envoyer un e-mail au milieu d’une requête pose deux problèmes : le fournisseur peut être lent ou en panne, et si la transaction échoue après l’envoi, on a prévenu d’un événement qui n’a pas eu lieu.

Le motif *outbox* :

1. dans la **même transaction** que la modification métier, on insère une ligne dans la table `Outbox` (« e-mail à envoyer à tel destinataire chiffré, gabarit X ») ;
2. une **tâche de fond** lit les lignes en attente toutes les 15 secondes, envoie, marque `SentAt` ;
3. en cas d’échec, elle réessaie à 1, 5 puis 30 minutes (`Attempts`, `NextAttemptAt`), puis alerte.

L’envoi devient asynchrone, fiable et rejouable. La destination est chiffrée (`ToEnc`) et le contenu ne contient jamais de coordonnée.

## Tâches de fond

Les tâches périodiques (spécifications §10 : outbox, expirations, détection d’abus, purges, ancrage du journal) seront des `BackgroundService` :

```csharp
internal sealed class ExpirationJob(IServiceScopeFactory scopes, TimeProvider time, ILogger<ExpirationJob> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await using var scope = scopes.CreateAsyncScope();                 // un BackgroundService est singleton :
            var db = scope.ServiceProvider.GetRequiredService<JoignableDbContext>();   // on crée un scope par tour
            // prendre un verrou consultatif PostgreSQL, puis faire le travail
        }
    }
}

// Enregistrement :
services.AddHostedService<ExpirationJob>();
```

Points clés : créer un scope à chaque exécution (voir [injection de dépendances](../02-framework/03-injection-de-dependances.md)), respecter `stoppingToken`, attraper et journaliser les exceptions pour qu’une erreur ne tue pas la boucle, et prendre un **verrou consultatif** (`pg_try_advisory_lock`) pour qu’une seule instance exécute la tâche.

## Webhook WhatsApp idempotent

Le webhook `/webhooks/whatsapp` (jalon M2) recevra les messages entrants de Meta :

- **signature obligatoire** : vérifier l’en-tête `X-Hub-Signature-256` (HMAC du corps brut) avant tout traitement, comparaison à temps constant ;
- **idempotence** : Meta peut renvoyer le même message plusieurs fois ; l’index unique sur `ProviderMessageId` garantit qu’il n’est traité qu’une fois ;
- **réponse rapide** : répondre `200` vite ; tout traitement long passe par une table et une tâche de fond.

Ce sera un point de terminaison minimal (`app.MapPost("/webhooks/whatsapp", …)`), pas une page Razor.

## Autorisation sur la ressource

Une politique dit « ce type d’utilisateur peut voir les pages de ce dossier » ; il faut en plus vérifier que **cette** ressource lui appartient. Voir [authentification et autorisation](../02-framework/07-authentification-et-autorisation.md#autorisation-sur-la-ressource). Réflexe : filtrer chaque requête par l’identifiant de l’utilisateur connecté, et répondre 404 plutôt que 403.

## Suppression logique et purge

Profils et relations ne sont pas supprimés immédiatement : une colonne `DeletedAt` est renseignée, puis une tâche purge définitivement après un délai. Conséquence en codant : **toute requête sur ces tables doit exclure les lignes supprimées.** EF Core le permet automatiquement avec un *filtre de requête global* :

```csharp
builder.HasQueryFilter(p => p.DeletedAt == null);
```

Au retrait d’une relation, en revanche, les colonnes `PhoneEnc` et `EmailEnc` sont vidées **immédiatement** (droit des personnes, spécifications §8).

## Interrupteurs de configuration

`FeatureOptions` ([JoignableOptions.cs](../../../src/Joignable.Web/Infrastructure/JoignableOptions.cs)) porte des interrupteurs : `RegistrationOpen`, `SmsFallbackEnabled`, `RequesterSignupOpen`, `ReadOnlyMode`. Une fonctionnalité conditionnelle lit l’interrupteur via `IOptionsSnapshot<FeatureOptions>` et doit fonctionner correctement dans les deux positions. `ReadOnlyMode` en particulier devra être respecté par toute page qui écrit.
