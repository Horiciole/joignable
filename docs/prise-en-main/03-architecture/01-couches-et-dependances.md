# Couches et dépendances

## La règle de dépendance

Les références entre projets ne vont que **vers l’intérieur** :

```text
Web ──▶ Infrastructure ──▶ Application ──▶ Domain
```

- **Domain** ne référence rien. Pas même un paquet NuGet (voir [Joignable.Domain.csproj](../../../src/Joignable.Domain/Joignable.Domain.csproj)).
- **Application** ne référence que Domain.
- **Infrastructure** référence Application (donc Domain), et les bibliothèques techniques : EF Core, Npgsql, libphonenumber.
- **Web** référence Infrastructure et ASP.NET Core.

Cette règle est garantie par les `<ProjectReference>` : si du code du domaine essayait d’utiliser `JoignableDbContext`, il ne compilerait pas, faute de référence. C’est une protection mécanique, pas une simple convention.

Le principe vient de l’architecture dite « propre » (*clean architecture*) ou « hexagonale » : le cœur métier ne connaît pas les détails techniques ; ce sont les détails techniques qui s’adaptent au cœur.

## Ce qui va où

| Projet | Contient | Ne contient pas | Exemples actuels |
| --- | --- | --- | --- |
| **Domain** | énumérations, entités et valeurs métier, règles **pures** (entrée → sortie, sans effet de bord) | accès à la base, au réseau, à l’heure système, à la configuration, à `HttpContext` | [AccessDecisionService](../../../src/Joignable.Domain/Access/AccessDecisionService.cs), [QuotaPolicy](../../../src/Joignable.Domain/Access/QuotaPolicy.cs), [Enums](../../../src/Joignable.Domain/Enums/Enums.cs) |
| **Application** | **interfaces** des services techniques dont le métier a besoin ; **services applicatifs** qui orchestrent un cas d’usage (charger les données, appeler le domaine, enregistrer, notifier) | implémentation technique (SQL, cryptographie, HTTP) | [IClock](../../../src/Joignable.Application/Abstractions/IClock.cs), [IFieldEncryptor](../../../src/Joignable.Application/Abstractions/Security.cs), [ISmsSender](../../../src/Joignable.Application/Abstractions/Messaging.cs) ; à venir : `ContactRevealService` |
| **Infrastructure** | **implémentations** des interfaces : EF Core et migrations, chiffrement, normalisation des numéros, fournisseurs SMS et e-mail, WhatsApp ; l’enregistrement de ces services | pages, logique métier | [AesGcmFieldEncryptor](../../../src/Joignable.Infrastructure/Security/AesGcmFieldEncryptor.cs), [PhoneNormalizer](../../../src/Joignable.Infrastructure/Contacts/PhoneNormalizer.cs), [JoignableDbContext](../../../src/Joignable.Infrastructure/Persistence/JoignableDbContext.cs), [DependencyInjection](../../../src/Joignable.Infrastructure/DependencyInjection.cs) |
| **Web** | pages Razor, middleware, configuration HTTP, authentification, webhook, CSS et JS | règles métier, requêtes complexes | [WebSetup](../../../src/Joignable.Web/Infrastructure/WebSetup.cs), [SecurityHeadersMiddleware](../../../src/Joignable.Web/Infrastructure/SecurityHeadersMiddleware.cs), [Pages](../../../src/Joignable.Web/Pages/) |

### Questions à se poser pour placer du code

1. **Est-ce une règle qu’on pourrait expliquer à quelqu’un du métier, sans parler de technique ?** (« un demandeur suspendu est refusé », « 2 demandes par jour pour un compte neuf ») → **Domain**.
2. **Est-ce l’enchaînement d’un cas d’usage ?** (« pour révéler un contact : décider, journaliser, déchiffrer, notifier ») → **Application**.
3. **Est-ce que ça parle à PostgreSQL, à une API externe, au système de fichiers, ou utilise une bibliothèque technique ?** → **Infrastructure**, derrière une interface déclarée dans Application.
4. **Est-ce que ça concerne HTTP, le HTML, les cookies ?** → **Web**.

### Une particularité : `IAccessDecisionService` est dans Domain

L’interface du service de décision est déclarée dans le domaine, à côté de son implémentation, et non dans Application. C’est logique : son implémentation est pure et n’a aucune raison de changer selon l’infrastructure. L’interface sert à l’injecter et à rappeler qu’**il n’existe qu’une seule porte** pour décider d’un accès. Elle est enregistrée avec les autres services dans `AddJoignableInfrastructure`.

## Pourquoi ce découpage

| Bénéfice | Concrètement dans Joignable |
| --- | --- |
| **Les règles sensibles sont testables sans rien démarrer** | les tests du service de décision n’ont besoin ni de base, ni de Docker, ni de serveur web : ils s’exécutent en millisecondes |
| **Les règles sensibles sont lisibles** | le tableau des spécifications §7 se retrouve presque mot pour mot dans [AccessDecisionService.cs](../../../src/Joignable.Domain/Access/AccessDecisionService.cs), sans code technique autour |
| **On change un détail technique sans toucher au métier** | brancher un vrai fournisseur SMS ne modifie qu’Infrastructure et une ligne d’enregistrement |
| **On sait où chercher** | une question de cookie est dans Web, une question de chiffrement dans Infrastructure/Security |

## Ce qu’il ne faut pas faire

- **Mettre de la logique métier dans une page.** Un `OnPostAsync` doit rester court : valider la saisie, appeler un service, rediriger. Si une condition métier apparaît dans un modèle de page, elle a probablement sa place dans le domaine ou dans un service applicatif.
- **Faire lire `DateTimeOffset.UtcNow` au domaine.** L’heure est une dépendance externe : elle est passée en paramètre (`QuotaPolicy.WouldExceed(…, now, …)`) ou obtenue par `IClock`.
- **Ajouter une référence de projet « pour aller plus vite »**, par exemple de Domain vers Infrastructure. La compilation l’accepterait, mais toute l’architecture serait compromise.
- **Créer des couches vides par principe.** Le projet n’a ni « repositories » génériques, ni DTO dupliquant chaque entité. On ajoute une abstraction quand elle sert (tests, remplaçabilité, sécurité), pas avant.

## Et les tests ?

Les projets de test peuvent référencer ce dont ils ont besoin. [Joignable.Domain.Tests](../../../tests/Joignable.Domain.Tests/Joignable.Domain.Tests.csproj) référence aussi Infrastructure, pour tester le chiffrement et la normalisation des numéros sans base de données.
