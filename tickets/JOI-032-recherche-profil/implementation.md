# Implémentation

## Ce qui a été fait

- `/recherche` (demandeurs vérifiés) : nom, prénom et ville **exacts**, comparés sur les formes normalisées (sans accents, minuscules) ; trois résultats au plus (prénom, initiale du nom, ville, bouton « Faire une demande »), sinon « Plusieurs personnes correspondent » ; dix recherches par jour.
- Table `ProfileSearches` (nombre de résultats) pour les quotas et la détection d’abus (JOI-043).

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/AccessTests.cs` `Recherche_ExacteSeulement` : nom incomplet → rien ; prénom seul → rien ; casse et accents différents mais complets → trouvé.
