# Remarques

- **Critère d’acceptation non coché** : la page d’inscription n’existe pas encore. Le simulateur fait déjà passer une vérification `Register` à `Verified` sans téléphone ; le parcours d’inscription complet sera vérifié avec JOI-014 (test Playwright à écrire avec `WhatsAppSimulator`), et ce ticket passera alors à `Terminé`.
- Le script envoie `phone_number_id = "0"` : si `WhatsApp:PhoneNumberId` est renseigné sur l’instance visée, le message est ignoré (réponse `200`, aucun effet). Ne pas le renseigner en développement.
