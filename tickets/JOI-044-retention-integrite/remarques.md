# Remarques

- Serveur déjà installé : le script d’initialisation ne repasse pas sur un volume existant. Créer le rôle à la main (`CREATE ROLE joignable_maintenance LOGIN PASSWORD '…'; GRANT CONNECT ON DATABASE joignable TO joignable_maintenance;`), puis relancer les migrations.
- La purge des profils supprime aussi les demandes d’accès liées (la ligne du journal, elle, reste jusqu’à sa propre purge).
