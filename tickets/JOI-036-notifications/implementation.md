# Implémentation

## Ce qui a été fait

- Table `Notifications` (JOI-024) ; `NotificationService` : notification dans l’application avec le texte complet, e-mail par l’Outbox **seulement à une adresse vérifiée**, gabarit générique par type sans aucune donnée personnelle (`NotificationEmailTemplate`) ; jamais de SMS.
- Accès : « {demandeur} a vu le contact de {proche} (motif) » pour le titulaire ; relais : notification dans le compte du proche.
- Pastille du nombre de non lues sur l’onglet Journal ; liste dans `/journal`, marquée lue à l’ouverture.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/AccessTests.cs` `GabaritsDEmail_SansNumeroNiNomDeProche` : chaque gabarit, pour chaque type, sans numéro, adresse ni nom de proche.
- `Journal_SignalementPuisSanction` : pastille présente, puis disparue après l’ouverture du journal.
