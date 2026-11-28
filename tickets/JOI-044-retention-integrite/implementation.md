# Implémentation

## Ce qui a été fait

- `RetentionJob` (quotidien) : fichiers des pièces d’identité arrivés à `RetainUntil` effacés du volume (la décision reste) — `RetainUntil` repart d’un an à chaque demande ; profils supprimés depuis 30 jours purgés avec leurs proches et leurs demandes ; ancrage : dernière empreinte des deux journaux envoyée par e-mail (gabarit `AuditAnchor`) aux super administrateurs dont l’adresse est vérifiée.
- `ChainVerificationJob` (hebdomadaire) : vérification complète des deux journaux depuis le dernier point de contrôle ; rupture → journal technique « ALERTE » et notification aux super administrateurs.
- `AuditPurgeJob` (mensuel) : point de contrôle (`AuditCheckpoints` : dernière ligne supprimée et son empreinte), puis suppression des lignes de plus de 12 mois par le rôle **`joignable_maintenance`** (`ConnectionStrings:Maintenance`), seul autorisé à supprimer dans les journaux. Sans cette connexion : purge sautée, avertissement.
- Rôle de maintenance : créé par `deploy/postgres/init/01-roles.sh` si `db_maintenance_password` est fourni ; droits accordés par la migration `AntiAbusConservation` ; secrets générés par `install-prod.sh`.
- Durées réglables (`Retention:AuditLogDays`, `Retention:DeletedProfileDays`), à valider (JOI-007).

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/HardeningTests.cs` : **`LigneModifieeALaMain_DetecteeParLaVerificationHebdomadaire`** (aucune alerte tant que la chaîne est intacte, alerte avec le numéro de ligne après modification), `Purge_JournauxDePlusDUnAn_PointDeControlePuisChaineToujoursIntacte`, `Conservation_PiecesEchuesEffaceesEtProfilsSupprimesPurges`, `Ancrage_DerniereEmpreinteEnvoyeeAuSuperAdministrateur`.
- `AuditLogTests.RoleDeLApplication_NePeutNiModifierNiSupprimer` : le rôle de l’application ne peut toujours rien supprimer.
