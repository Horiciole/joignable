# Implémentation

## Ce qui a été fait

- `/admin/identites` : file par ancienneté. `/admin/identites/{id}` (second facteur de moins de 15 minutes) : pièce et selfie **déchiffrés en flux** (`no-store`), chaque affichage journalisé (`IdentityFileViewed`) ; approbation (rôle `Requester`, notification) ou refus avec motif transmis au demandeur.
- Décisions dans `AdminAuditLog` : `IdentityApproved`, `IdentityRejected` (motif). Tableau de bord : nombre de pièces en attente.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/AccessTests.cs` `RefusDIdentite_TraceAvecAdministrateurDateEtMotif` : ligne avec l’administrateur, la date et le motif ; `DevenirDemandeur_…` pour l’approbation.
- Pages d’administration : parcours de bout en bout (`tests/Joignable.E2E/EndToEndTests.cs`).
