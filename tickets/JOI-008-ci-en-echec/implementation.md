# Implémentation

## Ce qui a été fait

- `.github/workflows/ci.yml` : `dotnet ef` reçoit `--configuration Release` (`-c` désigne le contexte, l’outil cherchait dans `bin/Debug`).
- `.github/workflows/ci.yml` : Gitleaks lancé par son image Docker, sans licence.
- `.gitleaksignore` : ignore le seul signalement des clés de développement publiques de `appsettings.Development.json`.
- `.github/workflows/ci.yml` : noms d’images en minuscules pour le registre.

## Comment c’est vérifié

Par l’exécution de la CI sur la demande de fusion.
