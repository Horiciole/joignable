# Sécurité par conception

Joignable manipule des numéros de téléphone que leurs propriétaires n’ont confiés que sous conditions. La sécurité n’est donc pas une couche ajoutée à la fin : elle structure le code. Ce document résume ce qu’il faut savoir **en tant que développeur** ; la référence complète est dans les [spécifications, sections 8 et 10](../../specifications-techniques.md#8-chiffrement-journal-daudit-et-protection-des-données).

## Les règles à appliquer en codant

1. **Toute décision d’accès à un contact passe par `IAccessDecisionService`.** Pas de raccourci, même pour un cas « évident ».
2. **Aucun numéro n’est déchiffré ailleurs que dans le service de révélation** (et la page de consultation journalisée du super administrateur).
3. **Le journal d’accès est écrit avant toute révélation**, dans la même transaction : si l’écriture échoue, rien n’est montré.
4. **Jamais de coordonnée** (numéro, e-mail) dans un journal technique, une URL, un message d’exception, une notification ou un e-mail.
5. **Jamais de masquage fait à la main** dans une page : utiliser `IContactMasker`.
6. **Aucun style ni script en ligne** : la CSP les bloque.
7. **Aucun secret dans le dépôt**, sauf les clés publiques de développement clairement marquées.

## Trois façons de « cacher » une donnée, trois usages

Le projet emploie trois techniques distinctes, à ne pas confondre :

| Technique | Réversible ? | Usage | Implémentation |
| --- | --- | --- | --- |
| **Chiffrement** AES-256-GCM | oui, avec la clé | stocker un numéro ou un e-mail qu’il faudra relire (colonnes `*Enc`) | [AesGcmFieldEncryptor](../../../src/Joignable.Infrastructure/Security/AesGcmFieldEncryptor.cs) |
| **Empreinte de recherche** HMAC-SHA256 | non | retrouver une ligne par numéro sans le stocker en clair (colonnes `*Hash`, index uniques) | [HmacLookupHasher](../../../src/Joignable.Infrastructure/Security/Hashers.cs) |
| **Empreinte de secret** HMAC avec poivre | non | vérifier un code de vérification ou un jeton sans le stocker | [PepperedSecretHasher](../../../src/Joignable.Infrastructure/Security/Hashers.cs) |

Et une quatrième pour l’affichage : le **masquage** (`+237 6•• ••• •12`), par [ContactMasker](../../../src/Joignable.Infrastructure/Contacts/ContactMasker.cs).

### Chercher un utilisateur par numéro

```csharp
if (!phones.TryNormalize(saisie, out var e164)) { /* numéro invalide */ }
var hash = lookupHasher.Hash(e164);                                          // toujours sur la forme normalisée E.164
var user = await db.Users.SingleOrDefaultAsync(u => u.PhoneHash == hash, ct);
```

La normalisation est indispensable : « 690 00 00 12 », « +237690000012 » et « 00237 690000012 » doivent donner la même empreinte.

### Stocker un numéro

```csharp
var id = Guid.CreateVersion7();
relation.PhoneEnc = encryptor.Encrypt(e164, id, nameof(Relation.PhoneEnc));
relation.PhoneHash = lookupHasher.Hash(e164);
```

L’identifiant de la ligne et le nom de la colonne entrent dans les **données authentifiées** du chiffrement : un chiffré copié vers une autre ligne ou une autre colonne ne se déchiffre pas. Il faut donc connaître l’identifiant **avant** de chiffrer, et passer exactement les mêmes valeurs au déchiffrement.

### Vérifier un code

```csharp
verification.CodeHash = secretHasher.Hash(code);               // à la création, seul le hash est stocké
…
if (secretHasher.Verify(codeRecu, verification.CodeHash)) …    // comparaison à temps constant
```

`Verify` utilise `CryptographicOperations.FixedTimeEquals` : le temps de comparaison ne dépend pas du nombre de caractères corrects, ce qui empêche de deviner un code octet par octet. N’écrivez jamais `hash1.SequenceEqual(hash2)` pour un secret.

### Générer un code ou un jeton

Toujours via `ISecretGenerator` (générateur cryptographique), jamais avec `Random` :

```csharp
generator.NewCode(8);        // code court lisible, alphabet sans 0/O/1/I
generator.NewToken(128);     // jeton de profil public (22 caractères)
generator.NewToken(256);     // jeton d’invitation (43 caractères)
```

## Rotation des clés

Chaque valeur chiffrée commence par l’identifiant de la clé qui l’a chiffrée. On peut donc ajouter une nouvelle clé, la déclarer courante, et continuer à lire les anciennes valeurs ; `NeedsReencryption` permet à une tâche de réécrire progressivement les lignes. La procédure est dans [installation, section 2.8](../../installation.md#28-rotation-des-clés-de-chiffrement).

Changer la clé des **empreintes**, en revanche, oblige à recalculer toutes les empreintes : opération exceptionnelle.

## Défense en profondeur côté web

| Mesure | Où | Contre quoi |
| --- | --- | --- |
| CSP stricte, `X-Frame-Options: DENY`, `nosniff` | [SecurityHeadersMiddleware](../../../src/Joignable.Web/Infrastructure/SecurityHeadersMiddleware.cs) | injection de script, intégration dans un cadre malveillant |
| `Referrer-Policy: no-referrer` | idem | fuite des jetons présents dans les URL vers d’autres sites |
| `noindex`, `no-store` sur `/p`, `/i`, `/c` | idem | indexation et mise en cache des pages par jeton |
| Cookie `__Host-`, `HttpOnly`, `Secure`, `SameSite=Lax` | [WebSetup](../../../src/Joignable.Web/Infrastructure/WebSetup.cs) | vol ou détournement de session |
| Jeton antifalsification | Razor Pages, par défaut | CSRF |
| Encodage HTML par défaut | Razor | XSS |
| Requêtes paramétrées | EF Core | injection SQL |
| Limites de débit | `AddRateLimiter` | force brute, énumération des codes |
| En-têtes transférés acceptés seulement depuis Caddy | `ForwardedHeadersOptions` | usurpation d’adresse IP |
| HSTS | hors développement | rétrogradation vers HTTP |
| Rôle PostgreSQL de l’application sans `UPDATE`/`DELETE` sur les journaux d’audit | migrations | effacement des traces |
| Masquage des propriétés sensibles dans Serilog | [SerilogSetup](../../../src/Joignable.Web/Infrastructure/SerilogSetup.cs) | fuite par les journaux |

Ces mesures sont couvertes par des tests d’intégration de non-régression ([FoundationTests.cs](../../../tests/Joignable.Web.IntegrationTests/FoundationTests.cs)). Si vous ajoutez une mesure, ajoutez son test.

## Réflexes de revue

Avant de proposer une modification, vérifiez :

- [ ] Aucune coordonnée dans un `Log…`, un message d’exception, une URL, un `TempData`.
- [ ] Toute donnée venant de l’utilisateur est validée côté serveur.
- [ ] Toute page qui affiche une ressource vérifie qu’elle appartient à l’utilisateur connecté.
- [ ] Les nouvelles pages sont dans le bon dossier (donc la bonne politique d’autorisation).
- [ ] Les comparaisons de secrets se font à temps constant.
- [ ] Pas de `Html.Raw` sur une donnée utilisateur, pas de style ni de script en ligne.
- [ ] Aucun nouveau secret dans `appsettings.json`.
