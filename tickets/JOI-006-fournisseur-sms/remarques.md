# Remarques

- Le plafond mensuel global et l’alerte à 80 % (JOI-018) protègent le budget quel que soit le fournisseur.
- Un identifiant d’expéditeur alphanumérique peut demander un enregistrement préalable auprès des opérateurs.

## Trois connecteurs prêts, choix par configuration (novembre 2026)

Pour ne pas bloquer le choix sur du code, trois fournisseurs avec offre d’essai gratuite sont branchés derrière `ISmsSender` (`src/Joignable.Infrastructure/Messaging/SmsProviders.cs`) : **Twilio**, **Vonage** et **Infobip**. On choisit avec `SMS_PROVIDER` ; le secret est dans `deploy/secrets/sms_secret`. L’application refuse de démarrer s’il manque un réglage. La page `/dev/sms` envoie un SMS de test par le fournisseur configuré, pour valider des identifiants en local.

Procédure de création de compte à la production pour chacun : [docs/integrations/whatsapp-et-sms.md](../../docs/integrations/whatsapp-et-sms.md#3-sms-de-repli--twilio-vonage-ou-infobip).

Reste à décider (critères d’acceptation) : tester la délivrabilité vers Orange et MTN Cameroun avec au moins deux fournisseurs, comparer le prix par SMS et l’enregistrement de l’expéditeur `Joignable`, puis consigner le choix dans `decisions.md`.
