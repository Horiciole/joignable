# Remarques

- Critère vérifié avec JOI-014 : `tests/Joignable.E2E/RegistrationTests.cs` fait une inscription complète en local, sans téléphone, avec `WhatsAppSimulator`.
- Le script envoie `phone_number_id = "0"` : si `WhatsApp:PhoneNumberId` est renseigné sur l’instance visée, le message est ignoré (réponse `200`, aucun effet). Ne pas le renseigner en développement.
