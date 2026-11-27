# Implémentation

## Ce qui a été fait

- `/journal` (écran 4) : par accès, demandeur (nom vérifié), heure du Cameroun, type (accès direct ou relayé), motif, proche consulté, bouton « Signaler un abus » ; 12 mois, 100 lignes ; mention de conservation et de transmission aux autorités ; notifications en dessous.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/AccessTests.cs` `Journal_SignalementPuisSanction`. Rendu à 360 px : parcours de bout en bout.
