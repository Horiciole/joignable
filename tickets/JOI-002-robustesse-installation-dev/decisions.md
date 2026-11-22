# Décisions techniques

## Port de la base de développement

Plutôt que d’imposer l’arrêt du PostgreSQL local, le script choisit un port libre (5432, puis 5433 à 5450), le garde dans `.env.dev` (non versionné) et règle la chaîne de connexion avec `dotnet user-secrets`, lus automatiquement en développement et hors du dépôt.

## Pas de `sudo` pour le poste de développement

Le script demande lui-même le mot de passe pour les étapes système. Root sans `sudo` reste accepté (CI, conteneurs).
