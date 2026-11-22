# Implémentation

## Ce qui a été fait

- Domaine : `src/Joignable.Domain/Outbox/OutboxMessage.cs` (destinataire chiffré, gabarit, données JSON, statut `Pending`/`Sent`/`Failed`, essais, prochain essai, date d’envoi, dernier type d’erreur) ; reprises après 1, 5 puis 30 minutes, abandon au 4ᵉ échec ou tout de suite si l’erreur est définitive. Énumérations `OutboxChannel` et `OutboxStatus`.
- Application (`src/Joignable.Application/Outbox/`) :
  - `EmailTemplates.cs` : `IEmailTemplate` (nom, rendu à partir de données sans coordonnées), `EmailTemplateRegistry`, `EmailLayout` (texte brut + HTML minimal entièrement encodé, sans ressource externe, pied de page « pas un service d’urgence officiel ») et un premier gabarit `Test`. JOI-015 et JOI-036 ajouteront les leurs.
  - `Outbox.cs` :
    - `OutboxWriter.EnqueueEmail` : chiffre le destinataire (identifiant de ligne + colonne), refuse un gabarit inconnu et toute donnée qui ressemble à une coordonnée (adresse ou 8 chiffres et plus) ; n’enregistre rien, le message part avec l’unité de travail de l’appelant ;
    - `OutboxDispatcher.DispatchDueAsync` : messages dus par lots de 20, quota horaire (`Outbox:MaxEmailsPerHour`), enregistrement après chaque message, abandon direct pour un canal SMS (jamais de SMS pour les notifications), un gabarit retiré ou des données illisibles.
- Infrastructure :
  - Table `Outbox` (migration `FileEnvoiOutbox`, création seule) : `Payload` en `jsonb`, index partiels sur `NextAttemptAt` (messages en attente) et `SentAt` (quota).
  - `Jobs/ScheduledJob.cs` : socle `BackgroundService` ; intervalle par `PeriodicTimer`, portée DI neuve par passage, verrou `pg_try_advisory_lock` sur une connexion à part (`Jobs/PostgresJobLock.cs`, rendu même si l’instance tombe), journal de durée et d’erreur sans arrêter la tâche ; `RunOnceAsync` public pour les tests ; `Jobs:Enabled` (faux dans les tests).
  - `Jobs/Jobs.cs` : `OutboxDispatchJob` (15 s, alerte `ALERTE Outbox` au niveau Erreur pour chaque abandon, avec l’identifiant seulement) et `ExpirationJob` (10 min, `IVerificationRepository.ExpireDueAsync` en une requête `UPDATE`).
- Configuration : sections `Outbox` et `Jobs` dans `appsettings.json` ; `SMTP_MAX_PER_HOUR` dans `.env.example`, `compose.yaml` et `docs/installation.md`.
- `Program.cs` : `UseSerilog(..., preserveStaticLogger: true)` ; chaque hôte garde son journal. Sans cela, plusieurs hôtes dans le même processus (tests en parallèle) écrivaient dans le puits du dernier démarré.

## Comment c’est vérifié

- Tests unitaires `Joignable.Domain.Tests/Outbox/OutboxMessageTests.cs` : calendrier des reprises, abandon, erreur définitive, détection des coordonnées dans les données, encodage HTML du gabarit.
- Tests d’intégration `OutboxTests` (base et Mailpit propres à la classe, horloge réglable, serveur SMTP qu’on peut couper) :
  - **serveur SMTP indisponible puis rétabli** : 1ᵉʳ essai en échec (« serveur injoignable », reprise à +1 min), pas de nouvel essai avant l’heure, puis l’e-mail arrive dans Mailpit ;
  - serveur toujours indisponible : `Failed` après 4 essais ;
  - quota horaire : 2 envoyés sur 3, le 3ᵉ part l’heure suivante ;
  - **deux instances** : verrou tenu par l’une, l’autre ne lance pas la tâche (une autre tâche, elle, tourne) ; six passages simultanés répartis sur deux instances n’envoient jamais deux e-mails en même temps et chaque e-mail part une fois. Contre-épreuve faite : sans verrou, ces deux tests échouent ;
  - expiration des vérifications ; destinataire chiffré en base ; données avec coordonnées et gabarit inconnu refusés.
- À la main : application en développement, tâches `Outbox` et `Expiration` exécutées sans erreur.
