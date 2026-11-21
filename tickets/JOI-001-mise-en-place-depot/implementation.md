# Implémentation

## Ce qui a été fait

### Solution

- `Joignable.sln`, `global.json` (SDK 10.0.100, montée de version mineure autorisée), `Directory.Build.props` (nullable, analyseurs `latest-recommended`, avertissements bloquants), `Directory.Packages.props`, `.editorconfig`, outils locaux `dotnet-ef` et `powershell` (`dotnet-tools.json`).

### Domaine (`src/Joignable.Domain`)

- `Enums/Enums.cs` : toutes les énumérations du modèle de données.
- `Access/AccessDecision.cs`, `AccessContext.cs`, `AccessDecisionService.cs` : décision pure, règles évaluées dans l’ordre du tableau §7.
- `Access/QuotaPolicy.cs` : 5 demandes par jour, 2 pour un compte de moins de 7 jours, 3 profils distincts par heure.

### Application et infrastructure

- Interfaces dans `src/Joignable.Application/Abstractions` : `IClock`, `IFieldEncryptor`, `ILookupHasher`, `ISecretHasher`, `ISecretGenerator`, `IPhoneNormalizer`, `IContactMasker`, `ISmsSender`, `IEmailSender`.
- `Security/AesGcmFieldEncryptor.cs`, `Hashers.cs`, `SecretGenerator.cs` (alphabet de 32 signes sans 0, O, 1, I) ; `Contacts/PhoneNormalizer.cs` (libphonenumber, région CM) et `ContactMasker.cs` (`+237 6•• ••• •12`).
- `Persistence/JoignableDbContext.cs` (clés de protection des données en base), migration `Initial`, fabrique de conception pour `dotnet ef` et l’exécutable de migration.
- Envoi SMS et e-mail : implémentations vides (`NullSmsSender`, `NullEmailSender`) qui ne journalisent aucune coordonnée.

### Web (`src/Joignable.Web`)

- `Infrastructure/WebSetup.cs` : Razor Pages avec politiques par dossier, localisation `fr-CM`, protection des données en base, cookie `__Host-joignable` (HttpOnly, Secure, SameSite=Lax), politiques `RequireHolder`, `RequireVerifiedRequester`, `RequireSuperAdmin`, en-têtes de transfert limités au réseau de Caddy, limites de débit, compression Brotli et gzip, HSTS, `/sante`.
- `Infrastructure/SecurityHeadersMiddleware.cs` : CSP stricte, `nosniff`, `no-referrer`, `X-Robots-Tag: noindex` et `no-store` sur `/p`, `/i`, `/c`.
- `Infrastructure/SerilogSetup.cs` : JSON sur la sortie standard ; enrichisseur qui masque toute propriété nommée comme un numéro ou un e-mail.
- Pages : accueil, erreurs (403, 404, 429, 500), vitrine `/dev/composants` en développement.
- `wwwroot/css/site.css` : variables de la charte, boutons, champs, pastilles, statuts, encadrés, cartes, listes, barre d’onglets ; mobile d’abord. Police Figtree auto-hébergée (licence OFL jointe), manifeste PWA.

### Tests

- 48 tests unitaires (décision d’accès, quotas, chiffrement, empreintes, générateur, numéros).
- 15 tests d’intégration sur PostgreSQL via Testcontainers (santé, en-têtes, pages par jeton, 404, masquage des journaux).
- 1 parcours Playwright à 360 × 640 et 1280 × 800 avec axe-core, ignoré sans `JOIGNABLE_E2E_BASE_URL`.

### Déploiement et outillage

- `Dockerfile` (cibles `app` et `migrator`), `compose.yaml`, `compose.dev.yaml`, `deploy/Caddyfile`, `deploy/postgres/init/01-roles.sh`, page de maintenance, `deploy/secrets/README.md`.
- `scripts/install-dev.sh`, `scripts/install-prod.sh`, `scripts/backup.sh` (pg_dump chiffré avec age).
- `.github/workflows/ci.yml` (compilation, tests, dépendances vulnérables, modèle EF, gitleaks, shellcheck, Playwright, images vers GHCR), `.github/dependabot.yml`.
- `README.md`, `docs/installation.md`.

## Comment c’est vérifié

- Pile de production lancée de bout en bout : migrations, droits du rôle `joignable_app`, HTTPS et HTTP/2 via Caddy, redirection HTTP, page de maintenance quand l’application est arrêtée, sauvegarde chiffrée puis relue.
