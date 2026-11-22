# Implémentation

## Ce qui a été fait

Partie code terminée ; la création de la boîte chez LWS et les enregistrements DNS restent à faire (voir `remarques.md`).

- `src/Joignable.Application/Abstractions/Messaging.cs` : `IEmailSender.SendAsync(EmailMessage)` (destinataire, sujet, texte brut, HTML facultatif) et `EmailDeliveryException` (`IsTransient`), sans adresse ni contenu, et **sans l’exception d’origine** : celles de MailKit citent les adresses refusées.
- `src/Joignable.Infrastructure/Messaging/SmtpOptions.cs` : `Host`, `Port` (465), `Security` (`SslOnConnect`, `StartTls`, `None`), `Username`, `Password` (secret), `FromAddress`, `FromName`, `TimeoutSeconds`. Validation au démarrage : `FromAddress` obligatoire, mot de passe obligatoire avec un identifiant, **`None` refusé hors boucle locale** (TLS obligatoire).
- `src/Joignable.Infrastructure/Messaging/SmtpEmailSender.cs` : MailKit 4.18, une connexion par e-mail ; en-têtes `Message-Id` sur le domaine d’expédition et `Auto-Submitted: auto-generated` ; échecs classés (serveur injoignable, TLS, authentification, destinataire refusé, codes 4xx temporaires et 5xx définitifs) pour les reprises de l’Outbox (JOI-019). Journal : `E-mail envoyé {MessageId}` ou `E-mail non envoyé : {Reason}`.
- `DependencyInjection.cs` : `SmtpEmailSender` si `Smtp:Host` est renseigné, sinon `NullEmailSender`.
- Développement : service Mailpit dans `compose.dev.yaml` (SMTP `127.0.0.1:1025`, boîte de réception <http://localhost:8025>), réglages dans `appsettings.Development.json` ; `install-dev.sh` l’annonce.
- Production : `SMTP_*` dans `.env.example` et `compose.yaml` ; secret `smtp_password` (fichier vide créé par `install-prod.sh`) dans `compose.yaml` et `deploy/secrets/README.md`.
- Commande `email tester <adresse>` (`src/Joignable.Web/Commands/AdminCommands.cs`) pour l’essai de délivrabilité depuis la recette : `sudo docker compose run --rm app email tester <adresse>`.
- `docs/installation.md` : Mailpit, variables `SMTP_*`, commandes d’exploitation.

## Comment c’est vérifié

- Tests d’intégration `SmtpEmailSenderTests` contre un vrai Mailpit (Testcontainers, `MailpitFixture`, réutilisable par JOI-019) :
  - l’e-mail arrive avec texte, HTML et expéditeur ;
  - serveur injoignable → `EmailDeliveryException` temporaire, sans exception interne, sans adresse ;
  - journaux sans adresse ni contenu, en cas de succès comme d’échec ;
  - validation des options (TLS hors boucle locale, expéditeur, mot de passe) ;
  - choix de l’expéditeur selon `Smtp:Host`.
- `PilotInviteTests` : commande `email tester` sans SMTP → code 1 ; arguments invalides → usage.
- À la main en développement : `email tester` arrive dans Mailpit ; l’adresse n’apparaît pas dans la sortie de l’application.
