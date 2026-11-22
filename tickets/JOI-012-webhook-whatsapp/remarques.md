# Remarques

- JOI-003 n’est nécessaire que pour la validation sur un vrai téléphone : le développement peut avancer avec le simulateur (JOI-013).
- Un message à mauvais code est compté à chaque livraison : Meta ne rediffuse que si la réponse n’est pas `200`, ce qui n’arrive qu’en cas de panne ; un compteur faussé d’un essai est acceptable.
- Le traitement se fait pendant la requête (quelques requêtes SQL) : assez rapide pour Meta au volume du pilote. Au-delà, passer par une file (Outbox entrante).
- À la mise en service (JOI-003) : renseigner `deploy/secrets/whatsapp_app_secret`, `WHATSAPP_PHONE_NUMBER_ID` et `WHATSAPP_BUSINESS_NUMBER`, puis inscrire l’URL `https://<domaine>/webhooks/whatsapp` avec le jeton de `whatsapp_verify_token` et l’abonnement au champ `messages`.
