# Décisions techniques

## Captcha : interface prête, prestataire à choisir

Le seuil et le parcours sont en place ; un captcha simulé sert au développement et aux tests. Sans prestataire en production, dépasser le seuil bloque la recherche par code pour la journée (le QR reste utilisable) : plus strict, mais sans dépendance tierce.
