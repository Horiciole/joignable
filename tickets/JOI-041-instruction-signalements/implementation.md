# Implémentation

## Ce qui a été fait

- `/admin/signalements` (ouverts, par ancienneté) et `/admin/signalements/{id}` (second facteur récent) : texte, demandeur (identité), motif déclaré, ligne du journal ; décision fondé / non fondé, sanction (avertissement, suspension, exclusion), motivation obligatoire.
- `ReportService.DecideAsync` : statut, sanction appliquée (`UserSessions.ChangeStatusAsync` : sessions coupées à la requête suivante), notification à l’auteur (et au demandeur en cas d’avertissement), `AdminAuditLog` (`ReportViewed`, `ReportUpheld` / `ReportRejected` avec sanction et motif).

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/AccessTests.cs` `Journal_SignalementPuisSanction` : suspension effective, ligne de journal avec l’administrateur et le motif, auteur prévenu, demandeur déconnecté.
