# Implémentation

## Ce qui a été fait

- `/signalement/{ligne}` : accessible au titulaire du profil, au proche concerné (avec un compte) et au demandeur ; texte de 10 à 2000 caractères ; bouton Braise (`btn--danger`).
- Table `Reports` (auteur, texte, statut, sanction, décision) ; accusé de réception à l’auteur ; alerte aux super administrateurs.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/AccessTests.cs` `Journal_SignalementPuisSanction` : un inconnu reçoit 404 ; le titulaire signale ; bouton rouge Braise.
