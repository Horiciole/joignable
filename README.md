# joignable

**Joindre les bons proches, vite.**

Joignable permet de joindre rapidement les proches d’une personne injoignable ou en détresse, sans jamais rendre leurs numéros publics. Chaque personne déclare ses proches prioritaires ; chaque proche consent et prouve que le numéro est bien le sien ; un demandeur identifié, qui donne son motif, peut ensuite les joindre, et chaque accès est tracé.

> Joignable n’est pas un service d’urgence officiel et ne remplace ni la police, ni les hôpitaux.

Projet à but non lucratif, pilote prévu à Yaoundé (Cameroun).

## Démarrage rapide

Poste de développement sous Ubuntu (installe .NET 10, Docker, PostgreSQL local) :

```bash
./scripts/install-dev.sh
```

```bash
dotnet watch --project src/Joignable.Web
```

Sans Docker, avec le PostgreSQL de la machine (et MailHog ou Mailpit s’il tourne) :

```bash
scripts/dev-sans-docker.sh
```

Puis <http://localhost:5080>. Serveur de production :

```bash
sudo ./scripts/install-prod.sh --domain joignable.net --email exploitation@exemple.org
```

Le détail (installation manuelle, tests, mises à jour, sauvegardes, dépannage) est dans **[docs/installation.md](docs/installation.md)**.

## Documentation

| Document                                                                     | Contenu                                                                               |
| ---------------------------------------------------------------------------- | ------------------------------------------------------------------------------------- |
| [Cahier des charges](docs/cahier-des-charges.md)                             | vision, acteurs, parcours, règles d’accès, conformité                                 |
| [Spécifications techniques du MVP](docs/specifications-techniques.md)        | architecture, modèle de données, sécurité, jalons                                     |
| [Charte graphique et écrans](docs/maquettes/charte-graphique-et-ecrans.html) | couleurs, typographie, composants, maquettes des 9 écrans (ouvrir dans un navigateur) |
| [Installation](docs/installation.md)                                         | développement et production                                                           |

| [Prise en main](docs/prise-en-main/README.md) | pour découvrir le code : bases de C#, d’ASP.NET Core et d’EF Core, architecture du projet, guide pour ajouter une fonctionnalité |
| [Tickets](tickets/README.md) | tous les tickets jusqu’au MVP : description, décisions, implémentation, remarques |

## Pile technique

- **C# / .NET 10 (LTS)**, ASP.NET Core **Razor Pages** rendues côté serveur, très peu de JavaScript ;
- **PostgreSQL 17** avec Entity Framework Core (Npgsql) ;
- CSS maison issu de la charte, police Figtree auto-hébergée, mobile d’abord (360 px) ;
- **Docker Compose** sur un seul serveur, **Caddy** pour le HTTPS automatique ;
- WhatsApp Business Platform (messages entrants uniquement) pour vérifier les numéros, SMS en repli.

## Organisation du dépôt

```text
src/
  Joignable.Domain          entités, énumérations, règles pures (décision d’accès, quotas)
  Joignable.Application     interfaces (horloge, chiffrement, SMS, e-mail…), services applicatifs
  Joignable.Infrastructure  EF Core et migrations, chiffrement AES-GCM, empreintes, numéros
  Joignable.Web             Razor Pages, sécurité HTTP, CSS et police, configuration
tests/
  Joignable.Domain.Tests            tests unitaires
  Joignable.Web.IntegrationTests    application sur un vrai PostgreSQL (Testcontainers)
  Joignable.E2E                     parcours navigateur (Playwright, axe-core)
deploy/                     Caddyfile, rôles PostgreSQL, page de maintenance, secrets (non versionnés)
scripts/                    installation dev et prod, sauvegarde
docs/                       cahier des charges, spécifications, maquettes, installation, prise en main
tickets/                    un dossier par ticket, jusqu’au MVP
```

## État d’avancement

Le suivi détaillé est dans [`tickets/`](tickets/README.md). Jalon **M1 — Fondations** des spécifications techniques (§12), tickets JOI-001 et JOI-002 :

- [x] solution en couches, gestion centralisée des paquets, analyseurs bloquants ;
- [x] intégration continue (compilation, tests, dépendances vulnérables, secrets, images Docker) ;
- [x] Docker Compose (Caddy, application, PostgreSQL, migrations) et scripts d’installation Ubuntu ;
- [x] mise en page et composants de la charte en CSS, accessibles (axe-core sans violation) ;
- [x] cookie de session `__Host-`, politiques d’autorisation, en-têtes de sécurité et CSP stricte, limites de débit ;
- [x] chiffrement des champs (AES-256-GCM avec rotation), empreintes HMAC, générateur de codes, normalisation et masquage des numéros ;
- [x] service de décision d’accès (§7) et quotas, testés règle par règle ;
- [x] journaux JSON sans coordonnées, vérification de santé `/sante` ;
- [ ] déploiement automatique sur la recette (hébergeur à choisir).

Prochain jalon : **M2 — Vérification des numéros** (tickets JOI-010 à JOI-019), en parallèle du cadrage M0 (JOI-003 à JOI-007).

## Règles de contribution

- Toute décision d’accès aux contacts passe par `IAccessDecisionService` ; aucun numéro n’est lu en clair ailleurs que dans le service de révélation.
- Jamais de coordonnée (numéro, e-mail) dans un journal, une URL ou une notification.
- Aucun style ni script en ligne : la CSP les bloque.
- Les textes de l’interface suivent le ton de la charte : vouvoiement chaleureux, phrases courtes, jamais alarmiste.
- Une branche par ticket, fusion après une CI verte ; le dossier du ticket est mis à jour dans le même commit que le code.
