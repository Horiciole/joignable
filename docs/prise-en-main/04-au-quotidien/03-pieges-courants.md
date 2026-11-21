# Pièges courants

## Erreurs des analyseurs

Les avertissements sont bloquants (`TreatWarningsAsErrors`). Voici ceux que vous rencontrerez le plus, avec leur correctif. Pour tout autre code, cherchez-le dans la documentation Microsoft (par exemple « CA1305 ») ; `Ctrl+.` propose souvent la correction.

| Code | Message (résumé) | Correctif |
| --- | --- | --- |
| **IDE0005** | using inutile | supprimer la ligne (`Ctrl+.` → « Supprimer les usings inutiles ») |
| **IDE0161** | utiliser un espace de noms limité au fichier | `namespace X;` au lieu de `namespace X { … }` |
| **CS8618** | propriété non nullable non initialisée | valeur par défaut (`= "";`, `= [];`), `required`, ou type nullable `string?` |
| **CS8602** / **CS8604** | déréférencement / argument possiblement `null` | tester (`is null`, `?.`, `??`) avant d’utiliser |
| **CA1062** | valider les arguments des méthodes publiques | `ArgumentNullException.ThrowIfNull(x);` en tête de méthode |
| **CA1307** / **CA1309** / **CA1310** | préciser `StringComparison` | `s.Contains(x, StringComparison.Ordinal)`, `string.Equals(a, b, StringComparison.Ordinal)` |
| **CA1305** | préciser la culture | `x.ToString(CultureInfo.InvariantCulture)` pour une valeur technique |
| **CA1304** / **CA1311** | préciser la culture pour la casse | `ToUpperInvariant()` / `ToLowerInvariant()` |
| **CA2234** | passer un `Uri` plutôt qu’une chaîne | `client.GetAsync(new Uri("/sante", UriKind.Relative))` |
| **CA1848** | utiliser `LoggerMessage` | méthode `[LoggerMessage]` `partial` (voir [journalisation](../02-framework/09-journalisation.md)) |
| **CA1822** | le membre peut être `static` | ajouter `static` s’il n’utilise aucun champ d’instance |
| **CA1852** | le type peut être `sealed` | ajouter `sealed` |
| **CA1812** | classe interne jamais instanciée | souvent un faux positif pour une classe créée par l’injection : vérifier qu’elle est bien enregistrée |
| **CA2201** | ne pas lever `Exception` ou `ApplicationException` | lever un type précis (`InvalidOperationException`…) |
| **CA1031** | ne pas attraper `Exception` | attraper un type précis, ou filtrer avec `when` |
| **CA1716** | nom identique à un mot-clé d’un autre langage .NET | renommer (par exemple un espace de noms nommé `Shared`, mot-clé de Visual Basic) |

Désactiver une règle se fait dans [.editorconfig](../../../.editorconfig), avec un commentaire expliquant pourquoi, et seulement après discussion. Pour une exception ponctuelle justifiée :

```csharp
#pragma warning disable CA1031 // Raison précise : la tâche de fond ne doit jamais s’arrêter sur une erreur.
catch (Exception ex) { … }
#pragma warning restore CA1031
```

## Pièges du langage

**`==` sur des objets.** Pour une classe, `==` compare les références. Pour un `record` ou une `string`, il compare les valeurs. Pour des `byte[]` (empreintes), il compare les références : utilisez `CryptographicOperations.FixedTimeEquals` (secrets) ou `SequenceEqual` (données non sensibles). Dans une requête EF Core, en revanche, `i.CodeHash == hash` est bien traduit en comparaison SQL des contenus.

**`DateTime` contre `DateTimeOffset`.** Le projet utilise `DateTimeOffset` partout, en UTC. `DateTime` a une propriété `Kind` source d’erreurs : évitez-le. Et jamais `DateTime.Now` : passez par `IClock` (voir [abstractions](../03-architecture/03-abstractions-et-composition.md)).

**Culture.** Le serveur tourne en culture `fr-CM` : `1.5.ToString()` donne `"1,5"`, et `double.Parse("1.5")` échoue. Pour tout ce qui est technique (journaux, formats de fichiers, calculs d’empreintes), utilisez `CultureInfo.InvariantCulture`.

**`async void`.** Les exceptions y sont perdues et l’appelant ne peut pas attendre. Toujours `async Task`.

**`.Result` et `.Wait()`.** Bloquent un fil du serveur, et peuvent provoquer des interblocages. Toujours `await`.

**Oublier `await`.** `db.SaveChangesAsync(ct);` sans `await` lance l’opération sans attendre son résultat : l’enregistrement peut ne pas avoir lieu avant la suite, et une erreur passera inaperçue. Le compilateur avertit (CS4014) : écoutez-le.

**Exécution différée de LINQ.** Une requête n’est exécutée qu’au moment où on la parcourt ; la parcourir deux fois l’exécute deux fois. Matérialisez (`ToList()`) si vous l’utilisez plusieurs fois.

**Modifier une collection pendant un `foreach`.** Lève une exception. Collectez d’abord ce qu’il faut changer, puis appliquez (c’est ce que fait `SensitivePropertyMasker` avec sa liste `toMask`).

**Structs et copies.** Un `struct` est copié à chaque affectation : modifier la copie ne modifie pas l’original. Rare dans ce projet.

## Pièges du framework

**Dépendance captive.** Un singleton ne doit pas recevoir de service scoped (comme le `DbContext`). Voir [injection de dépendances](../02-framework/03-injection-de-dependances.md).

**Requête EF Core non traduisible.** Une méthode C# maison dans un `Where` provoque à l’exécution : « The LINQ expression … could not be translated ». Calculez la valeur avant la requête, ou n’utilisez que des opérations traduisibles.

**Requêtes simultanées sur un même `DbContext`.** « A second operation was started on this context instance » : attendez chaque requête avant la suivante.

**Oublier `SaveChangesAsync`.** Les modifications d’entités restent en mémoire et sont perdues.

**Problème N+1.** Charger une liste puis, dans une boucle, faire une requête par élément. Préférez une seule requête avec `Select` ou `Include`.

**Ordre des middlewares.** `UseAuthorization` avant `UseAuthentication`, ou avant `UseRouting`, ne fonctionne pas. Voir [pipeline](../02-framework/05-pipeline-et-middleware.md).

**Page dans le mauvais dossier.** La politique d’autorisation dépend du dossier sous `Pages/`. Une page sensible créée hors des dossiers protégés est publique.

**Route en double.** Deux pages avec la même directive `@page "/…"` : erreur `AmbiguousMatchException` à l’exécution.

**Style ou script en ligne.** Fonctionne… sauf que le navigateur le bloque (CSP) et qu’un test d’intégration échoue. Mettez le code dans `wwwroot`.

**En-têtes modifiés trop tard.** Une fois le corps de la réponse commencé, les en-têtes ne peuvent plus changer (« Headers are read-only, response has already started »). Utilisez `Response.OnStarting`.

**Configuration absente en production.** Une clé définie seulement dans `appsettings.Development.json` n’existe pas en production. Ajoutez toujours une valeur par défaut sûre dans `appsettings.json`.

**Tests d’intégration qui supposent une base vide.** La base est partagée par toutes les classes de la collection : créez des données uniques et filtrez dessus.
