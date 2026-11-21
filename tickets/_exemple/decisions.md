# Décisions techniques

## Montrer la connexion précédente, pas la connexion en cours

Afficher la connexion en cours n’apprend rien au titulaire (c’est lui, maintenant). On garde donc deux valeurs : `LastLoginAt` (connexion en cours) et `PreviousLoginAt`, affichée dans les réglages.

*Écarté :* une table d’historique des connexions. Plus complète, mais elle stocke des données de plus, contraire au principe de minimisation, pour un besoin qui n’est pas exprimé.

## Pas d’adresse IP affichée

L’adresse IP n’aide pas un titulaire non technicien et constituerait une donnée personnelle de plus. Seule la date est affichée.
