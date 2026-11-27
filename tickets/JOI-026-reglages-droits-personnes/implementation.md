# Implémentation

## Ce qui a été fait

- `/reglages` : prénom sur la page publique, adresse e-mail (JOI-015), « Je suis le contact de » (retrait depuis son compte), lien vers la déconnexion de tous les appareils, export, suppression.
- `/reglages/export` : JSON (compte, profil, proches **sans leurs numéros ni e-mails**, consentements, journal d’accès), `no-store`.
- Suppression (taper `SUPPRIMER`) : profil supprimé logiquement (pages publiques aussitôt « introuvables »), proches retirés et coordonnées effacées, rôle de titulaire retiré, sessions coupées. Purge définitive : JOI-044.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/RelationsTests.cs` : `Suppression_PagePubliqueCommeInconnue_ProchesEffaces_SessionCoupee` (corps identique à un jeton inconnu), `Export_SansLesNumerosDesProches`.
