# Implémentation

## Ce qui a été fait

- `/demande/{jeton}` (écran 7) : motif en pastilles, explication, déclaration sur l’honneur dans l’encadré Braise ; non connecté → `/demandeur` ; identité non approuvée → `/verification-identite` ; retour ensuite à la demande.
- `AccessService.RequestAsync` : `AccessContext` (statut, identité, motif, déclaration, `QuotaPolicy` sur la table `AccessRequests`, proches validés), décision par `AccessDecisionService`, table `AccessRequests` (issue et raison du refus) ; quota dépassé → notification aux super administrateurs.
- Un message par issue (`RequestModel.DenyMessage`).

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/AccessTests.cs` `Demande_ChaqueIssueASonMessage` (motif absent, déclaration absente, « Autre » sans explication, aucun proche, quota d’un compte neuf), `Demande_NonConnecteOuNonVerifie_EnvoyeALaBonneEtape` ; identité et suspension : messages vérifiés.
