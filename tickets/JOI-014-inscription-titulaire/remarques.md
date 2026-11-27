# Remarques

- L’e-mail est enregistré mais **pas encore vérifié** : l’envoi du lien est JOI-015 (Outbox prête).
- Après l’inscription, retour à l’accueil en attendant `/profil` (JOI-020).
- Une collision du code court (32⁸ ≈ 10¹² possibilités) ferait échouer l’inscription sur l’index unique ; négligeable au pilote, à reprendre par un nouvel essai si le volume grandit.
- Tests Playwright avec l’inscription fermée : `JOIGNABLE_E2E_INVITE_CODES=code1,code2` (codes créés par `invitations creer`).
