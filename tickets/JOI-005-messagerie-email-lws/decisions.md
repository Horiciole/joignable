# Décisions techniques

## Boîte e-mail LWS en SMTP (décidé)

Pour commencer, une boîte e-mail LWS sert d’expéditeur : il y aura peu d’utilisateurs pendant le pilote, et c’est le coût le plus bas. Un service transactionnel pourra la remplacer plus tard sans toucher au reste du code, grâce à l’interface `IEmailSender`.

## MailKit plutôt que `System.Net.Mail.SmtpClient`

`SmtpClient` est déconseillé par Microsoft pour les nouveaux développements ; MailKit gère correctement TLS, l’authentification et les erreurs SMTP.

## Paramètres à relever

Hôte, port (465 en TLS implicite ou 587 en STARTTLS) et quota d’envoi horaire de l’offre LWS : à relever dans l’espace client LWS. Le service d’envoi de l’Outbox (JOI-019) respectera ce quota.
