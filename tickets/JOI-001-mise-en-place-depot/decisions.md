# Décisions techniques

## .NET 10 (LTS) et non .NET 11

.NET 11 est sorti en novembre 2026, mais c’est une version à support court. Les spécifications demandent la dernière LTS : tous les paquets sont figés sur la ligne 10.x dans `Directory.Packages.props`, et Dependabot ignore les montées de version majeure de `Microsoft.*` et `Npgsql*`.

## Format des valeurs chiffrées

AES-256-GCM avec un en-tête `version (1 octet) | longueur de l’identifiant de clé | identifiant de clé | nonce (12) | étiquette (16) | texte chiffré`. Les données authentifiées sont l’en-tête, l’identifiant de ligne et le nom de colonne : un chiffré copié vers une autre ligne ou une autre colonne est refusé. L’identifiant de clé permet la rotation sans tout réécrire d’un coup.

## Empreintes des codes et jetons

HMAC-SHA256 avec le poivre comme clé, plutôt que `SHA-256(poivre || secret)` : même coût, pas d’ambiguïté de construction. Comparaison à temps constant.

## Motif de refus supplémentaire

`DenyReason.ContactLimitReached` s’ajoute aux cinq motifs des spécifications, pour distinguer « plafond de contacts par demande atteint » de « plus aucun contact ».

## Secrets en fichiers

En production, l’application lit `/run/secrets` (un fichier par clé, `__` séparant les niveaux). L’image de migration n’a pas de shell : elle lit sa chaîne de connexion dans le fichier désigné par `JOIGNABLE_MIGRATIONS_CONNECTION_FILE`.

## Images Docker

`aspnet:10.0-noble-chiseled-extra` : sans shell, utilisateur non administrateur, mais avec ICU (culture `fr-CM`) et les fuseaux horaires (`Africa/Douala`).

## Deux rôles PostgreSQL

`joignable_migrator` (propriétaire du schéma) pour les migrations, `joignable_app` (données seulement) pour l’application. En développement, l’application utilise le rôle de migration pour appliquer les migrations au démarrage.
