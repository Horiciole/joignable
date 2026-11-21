# Concepts d’architecture

Joignable est un **monolithe en couches** : une seule application déployée, découpée en quatre projets dont les dépendances vont toutes dans le même sens. Ce dossier explique pourquoi le code est organisé ainsi et quelles règles en découlent.

| Fichier | Question à laquelle il répond |
| --- | --- |
| [01-couches-et-dependances.md](01-couches-et-dependances.md) | Dans quel projet mettre mon code ? Qui a le droit de dépendre de qui ? |
| [02-domaine-pur.md](02-domaine-pur.md) | Pourquoi le service de décision ne touche-t-il jamais la base ? |
| [03-abstractions-et-composition.md](03-abstractions-et-composition.md) | Pourquoi tant d’interfaces ? Où sont assemblés les morceaux ? |
| [04-securite-par-conception.md](04-securite-par-conception.md) | Comment les numéros sont-ils protégés, et quelles règles respecter en codant ? |
| [05-serveur-sans-etat-et-exploitation.md](05-serveur-sans-etat-et-exploitation.md) | Pourquoi le serveur ne garde-t-il rien en mémoire ? Comment est-il déployé ? |
| [06-motifs-a-venir.md](06-motifs-a-venir.md) | Quels motifs les prochains jalons vont-ils introduire (révélation, outbox, journal chaîné, tâches de fond) ? |

## En une image

```text
                 ┌──────────────────────────────────────────────┐
                 │ Joignable.Web                                │
                 │ Razor Pages, middleware, configuration,      │
                 │ authentification ; point d’assemblage        │
                 └───────────────┬──────────────────────────────┘
                                 │ référence
                 ┌───────────────▼──────────────────────────────┐
                 │ Joignable.Infrastructure                     │
                 │ EF Core, PostgreSQL, chiffrement, numéros,   │
                 │ SMS, e-mail : les implémentations            │
                 └───────────────┬──────────────────────────────┘
                                 │ référence
                 ┌───────────────▼──────────────────────────────┐
                 │ Joignable.Application                        │
                 │ interfaces (IClock, IFieldEncryptor,         │
                 │ ISmsSender…) et services applicatifs         │
                 └───────────────┬──────────────────────────────┘
                                 │ référence
                 ┌───────────────▼──────────────────────────────┐
                 │ Joignable.Domain                             │
                 │ énumérations, règles pures (décision         │
                 │ d’accès, quotas). Ne dépend de rien.         │
                 └──────────────────────────────────────────────┘
```

## Les décisions structurantes, rappelées

Elles viennent des [spécifications techniques, section 1](../../specifications-techniques.md#1-décisions-techniques-et-périmètre-du-mvp) :

- **Un seul projet déployable**, pas de microservices : un pilote n’a pas besoin de plus, et un monolithe bien découpé se scinde plus tard si nécessaire.
- **Rendu serveur** (Razor Pages), très peu de JavaScript : des pages légères pour un téléphone d’entrée de gamme sur un réseau lent.
- **Un seul chemin vers un numéro en clair**, précédé d’une décision et d’une ligne de journal.
- **Serveur sans état** : on pourra ajouter une seconde instance sans rien changer au code.
