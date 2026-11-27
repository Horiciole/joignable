# Implémentation

## Ce qui a été fait

- `Domain/Users/EmailVerification.cs` : jeton de 256 bits (empreinte seule), 24 heures, usage unique ; l’adresse visée est chiffrée dans la ligne. Table `EmailVerifications` (migration `ProchesNotificationsEmail`).
- `Application/Users/EmailVerificationService.cs` : `Enqueue` (lien + e-mail par l’Outbox, gabarit `EmailVerification`), `ChangeEmailAsync` (une adresse **vérifiée reste active jusqu’au clic** ; une adresse non vérifiée est remplacée tout de suite), `ResendAsync`, `VerifyAsync`.
- L’inscription (JOI-014) envoie le lien dans la même transaction que le compte.
- Page `/email/verifier/{jeton}` : « Adresse vérifiée », ou « Lien plus valable » avec renvoi depuis `/reglages`.
- Les notifications par e-mail ne partent qu’à une adresse vérifiée (`NotificationService`).

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/RelationsTests.cs` `VerificationEmail_LienUniqueEtAncienneAdresseGardeeJusquAuClic` : nouvelle adresse saisie, l’ancienne reste en place ; le lien (lu dans l’Outbox) vérifie la nouvelle ; un second clic affiche « Lien plus valable ».
- En développement, l’e-mail arrive dans Mailpit (<http://localhost:8025>).
