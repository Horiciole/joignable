# Outillage et débogage

## VS Code

Extensions recommandées :

| Extension | Identifiant | Apporte |
| --- | --- | --- |
| C# Dev Kit | `ms-dotnettools.csdevkit` | explorateur de solution, explorateur de tests, débogage (installe aussi l’extension C#) |
| C# | `ms-dotnettools.csharp` | complétion, navigation, erreurs en direct, refactorisations |
| EditorConfig | `editorconfig.editorconfig` | respect de [.editorconfig](../../../.editorconfig) |

Après installation, ouvrez le dossier du dépôt : l’extension charge [Joignable.sln](../../../Joignable.sln). Les erreurs des analyseurs s’affichent directement dans l’éditeur, avant même de compiler.

Raccourcis qui font gagner du temps :

| Action | Raccourci (Linux) |
| --- | --- |
| Aller à la définition | `F12` |
| Voir les références | `Maj+F12` |
| Renommer partout | `F2` |
| Actions rapides (ajouter un `using`, corriger une règle, générer un constructeur) | `Ctrl+.` |
| Rechercher un symbole dans la solution | `Ctrl+T` |
| Formater le document | `Ctrl+Maj+I` |

`Ctrl+.` est le plus utile : sur une erreur d’analyseur, il propose souvent la correction automatique.

JetBrains Rider est une alternative complète si vous la préférez.

## Déboguer

### L’application

1. Mettre un point d’arrêt (clic dans la marge, ou `F9`).
2. `F5` → choisir « C# » puis le projet `Joignable.Web`. L’extension utilise le profil de [launchSettings.json](../../../src/Joignable.Web/Properties/launchSettings.json) (port 5080, environnement `Development`).
3. Ouvrir <http://localhost:5080> ; l’exécution s’arrête sur le point d’arrêt.

Pendant l’arrêt : survoler une variable pour voir sa valeur, panneau *Variables* et *Espion*, console de débogage pour évaluer une expression, `F10` (pas à pas principal), `F11` (entrer dans la méthode), `F5` (continuer).

Alternative : lancer `dotnet watch` dans un terminal, puis *Exécuter → Attacher au processus* et choisir `Joignable.Web`.

### Un test

Dans l’explorateur de tests (icône fiole), clic droit sur un test → *Déboguer le test*. Ou le lien « Debug Test » au-dessus de la méthode.

### Voir le SQL généré par EF Core

Dans `appsettings.Development.json`, passer temporairement `Microsoft.EntityFrameworkCore.Database.Command` à `Information` dans `Serilog:MinimumLevel:Override`. Sans le commiter.

### Inspecter la base

```bash
docker compose -f compose.dev.yaml exec db psql -U postgres -d joignable
```

Puis `\dt` (tables), `\d "PilotInvites"` (structure ; les noms sont sensibles à la casse, d’où les guillemets), `SELECT …`.

## Aide-mémoire des commandes

### Tous les jours

```bash
docker compose -f compose.dev.yaml up -d --wait     # démarrer PostgreSQL
dotnet watch --project src/Joignable.Web            # lancer l’application avec rechargement
dotnet build                                         # compiler (analyseurs compris)
dotnet test                                          # tous les tests
dotnet test --filter "FullyQualifiedName~Quota"      # tests dont le nom contient « Quota »
dotnet format                                        # appliquer le style
```

### Base de données

```bash
EF="-p src/Joignable.Infrastructure -s src/Joignable.Infrastructure"
dotnet ef migrations add NomDeLaMigration $EF -o Persistence/Migrations
dotnet ef migrations list $EF
dotnet ef migrations remove $EF                      # retirer la dernière (si non partagée)
dotnet ef database update $EF                        # appliquer sans lancer l’application
dotnet ef database update NomPrecedent $EF           # revenir à une migration donnée
docker compose -f compose.dev.yaml down -v           # effacer la base de dev (puis up pour la recréer)
```

### Paquets

```bash
dotnet add src/Joignable.Infrastructure package NomDuPaquet   # ajoute la version dans Directory.Packages.props
dotnet list package --outdated
dotnet list package --vulnerable --include-transitive
```

### Secrets utilisateur (développement)

```bash
dotnet user-secrets set "Features:RegistrationOpen" "true" --project src/Joignable.Web
dotnet user-secrets list --project src/Joignable.Web
dotnet user-secrets remove "Features:RegistrationOpen" --project src/Joignable.Web
```

Pratique pour basculer un interrupteur localement sans modifier un fichier suivi par Git.

### Tests de parcours

```bash
JOIGNABLE_E2E_BASE_URL=http://localhost:5080 dotnet test tests/Joignable.E2E
```

### Quand plus rien ne compile sans raison

```bash
dotnet clean && dotnet build
# ou, plus radical :
find . -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} + && dotnet build
```

Dans VS Code : palette de commandes → « .NET: Restart Language Server » si l’éditeur affiche des erreurs que `dotnet build` ne voit pas.
