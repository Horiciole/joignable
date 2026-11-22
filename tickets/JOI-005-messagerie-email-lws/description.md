# JOI-005 · Envoi d’e-mails par une boîte LWS (SMTP)

| | |
| --- | --- |
| Statut | En cours |
| Jalon | M0 — Cadrage |
| Dépend de | [JOI-001](../JOI-001-mise-en-place-depot/) |
| Références | Spécifications techniques §10 (notifications, Outbox), §12 (question ouverte : fournisseur d’e-mail) |

## Contexte

L’application envoie peu d’e-mails : vérification de l’adresse, notifications d’accès, alertes au super administrateur. Le volume du pilote ne justifie pas un service transactionnel payant.

## Objectif

Remplacer `NullEmailSender` par un envoi SMTP réel via une boîte e-mail LWS, configuré par secrets.

## Périmètre

- Créer la boîte d’envoi (par exemple `ne-pas-repondre@joignable.net`) chez LWS.
- Implémenter `SmtpEmailSender : IEmailSender` avec MailKit (TLS obligatoire).
- Options `Smtp` : hôte, port, mode TLS, utilisateur, expéditeur, nom affiché ; mot de passe en secret (`smtp_password`).
- Configurer SPF, DKIM et DMARC du domaine pour la délivrabilité.
- Garder `NullEmailSender` en développement, ou un serveur de capture local (Mailpit) dans `compose.dev.yaml`.

## Hors périmètre

- File d’envoi et reprises : JOI-019 (Outbox).

## Critères d’acceptation

- [ ] Un e-mail de test part de la recette et arrive en boîte de réception (pas en indésirables) chez Gmail et Outlook.
- [x] Aucune adresse ni contenu d’e-mail dans les journaux.
- [x] Le mot de passe SMTP n’apparaît que dans `deploy/secrets/`.
