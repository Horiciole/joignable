# Abstractions et point d’assemblage

## Ports et adaptateurs

Le code métier et applicatif a besoin de services techniques : connaître l’heure, chiffrer, envoyer un SMS. Plutôt que d’appeler directement une bibliothèque, il dépend d’une **interface** déclarée dans Application (un *port*), et Infrastructure fournit l’**implémentation** (un *adaptateur*).

| Port (Application) | Adaptateur (Infrastructure) | Ce qu’on gagne |
| --- | --- | --- |
| [IClock](../../../src/Joignable.Application/Abstractions/IClock.cs) | [SystemClock](../../../src/Joignable.Infrastructure/SystemClock.cs) | figer l’heure dans un test (expiration d’un code, quotas sur 24 h) |
| [IFieldEncryptor](../../../src/Joignable.Application/Abstractions/Security.cs) | [AesGcmFieldEncryptor](../../../src/Joignable.Infrastructure/Security/AesGcmFieldEncryptor.cs) | le reste du code ignore tout de l’algorithme et du format |
| [ILookupHasher](../../../src/Joignable.Application/Abstractions/Security.cs), [ISecretHasher](../../../src/Joignable.Application/Abstractions/Security.cs) | [HmacLookupHasher, PepperedSecretHasher](../../../src/Joignable.Infrastructure/Security/Hashers.cs) | idem, et une seule façon de calculer une empreinte |
| [ISecretGenerator](../../../src/Joignable.Application/Abstractions/Security.cs) | [SecretGenerator](../../../src/Joignable.Infrastructure/Security/SecretGenerator.cs) | des codes prévisibles dans les tests |
| [IPhoneNormalizer](../../../src/Joignable.Application/Abstractions/Contacts.cs) | [PhoneNormalizer](../../../src/Joignable.Infrastructure/Contacts/PhoneNormalizer.cs) | libphonenumber reste confiné dans Infrastructure |
| [IContactMasker](../../../src/Joignable.Application/Abstractions/Contacts.cs) | [ContactMasker](../../../src/Joignable.Infrastructure/Contacts/ContactMasker.cs) | un seul endroit produit un numéro masqué |
| [ISmsSender, IEmailSender](../../../src/Joignable.Application/Abstractions/Messaging.cs) | [NullSmsSender, NullEmailSender](../../../src/Joignable.Infrastructure/Messaging/DevelopmentSenders.cs) | le fournisseur n’est pas encore choisi, et ça ne bloque personne |

L’interface est déclarée **du côté de celui qui l’utilise** (Application), pas du côté de celui qui l’implémente. C’est ce qui permet à la dépendance de pointer vers l’intérieur (principe d’inversion des dépendances).

### L’horloge : un cas d’école

`DateTimeOffset.UtcNow` paraît anodin, mais un code qui l’appelle directement est impossible à tester de façon fiable (« le code expire-t-il bien après 10 minutes ? »). D’où :

- le domaine reçoit l’heure **en paramètre** (`QuotaPolicy.WouldExceed(…, DateTimeOffset now, …)`) ;
- les services applicatifs la demandent à `IClock` ;
- `SystemClock` s’appuie sur `TimeProvider` du framework, qu’on peut remplacer par un `FakeTimeProvider` dans les tests.

Règle : **n’écrivez jamais `DateTime.Now`, `DateTimeOffset.Now` ni `DateTime.UtcNow` dans le code applicatif.** Toutes les heures sont en UTC ; la conversion en heure du Cameroun se fait seulement à l’affichage ([CameroonTime.cs](../../../src/Joignable.Web/Infrastructure/CameroonTime.cs)).

### Les objets nuls

[DevelopmentSenders.cs](../../../src/Joignable.Infrastructure/Messaging/DevelopmentSenders.cs) contient des implémentations qui **ne font rien** (motif *Null Object*). Le code qui envoie des SMS peut être écrit et testé dès maintenant ; le jour où le fournisseur est choisi, on écrit `TwilioSmsSender` (ou autre) et on change une ligne :

```csharp
services.AddSingleton<ISmsSender, NullSmsSender>();     // aujourd’hui
services.AddSingleton<ISmsSender, VraiSmsSender>();     // demain
```

### Quand ne pas créer d’interface

Une interface par classe n’est pas un objectif. On en crée une quand au moins une de ces raisons s’applique :

- la dépendance est **externe ou non déterministe** (heure, aléatoire, réseau, fournisseur) ;
- on veut **plusieurs implémentations** (vraie / nulle / factice) ;
- on veut **imposer un point de passage unique** (`IContactMasker`, `IAccessDecisionService`) ;
- la couche qui l’utilise **ne doit pas voir** la bibliothèque qui l’implémente.

Les modèles de pages, les petites classes utilitaires internes ou les records de données n’ont pas besoin d’interface. Le projet n’utilise pas non plus de *repository* générique au-dessus d’EF Core : le `DbContext` joue déjà ce rôle.

## Le point d’assemblage (*composition root*)

Toutes les correspondances interface → implémentation sont déclarées à **un seul endroit**, au démarrage :

| Fichier | Ce qu’il assemble |
| --- | --- |
| [DependencyInjection.cs](../../../src/Joignable.Infrastructure/DependencyInjection.cs) — `AddJoignableInfrastructure` | base de données, options de chiffrement, tous les services techniques, le service de décision |
| [WebSetup.cs](../../../src/Joignable.Web/Infrastructure/WebSetup.cs) — `AddJoignableWeb` | pages, localisation, protection des données, authentification, politiques, proxy, limites de débit, compression, santé |
| [Program.cs](../../../src/Joignable.Web/Program.cs) | appelle les deux, plus la configuration et Serilog |

Conséquences pratiques :

- Pour savoir **quelle implémentation** est utilisée pour une interface, regardez ces fichiers.
- Quand vous **créez un service**, enregistrez-le là, avec la bonne durée de vie (voir [injection de dépendances](../02-framework/03-injection-de-dependances.md)).
- Les services applicatifs (Application) seront enregistrés de la même façon, probablement dans une méthode `AddJoignableApplication` à créer le moment venu.
- Aucune autre partie du code ne fait `new SystemClock()` ou `new AesGcmFieldEncryptor(...)` : seuls les tests construisent des objets à la main.

## Dans les tests

Les abstractions servent d’abord aux tests :

```csharp
// Test unitaire : construction directe, dépendances choisies
var encryptor = new AesGcmFieldEncryptor(TestKeys.Options());

// Test d’intégration : remplacer un service dans l’application réelle
factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    s.AddSingleton<IClock>(new HorlogeFigee(new DateTimeOffset(2026, 11, 21, 8, 0, 0, TimeSpan.Zero)))));
```

Voir [TestKeys.cs](../../../tests/Joignable.Domain.Tests/Security/TestKeys.cs) et [tests](../02-framework/10-tests.md).
