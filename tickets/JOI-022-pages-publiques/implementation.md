# Implémentation

## Ce qui a été fait

- `/p/{jeton}` (`Pages/Visitor/Profile`) : initiale et prénom si `ShowFirstName`, explication, « Je suis un particulier » vers `/demande/{jeton}` ; services d’urgence annoncés pour plus tard.
- `/c/{code}` et `/c` (`Pages/Visitor/ByCode`) : saisie libre (`jn-7k4q 92ab`, avec ou sans tirets) ramenée au code, redirection vers `/p/{jeton}`, sinon « Code introuvable » en 404.
- Jeton inconnu, révoqué ou profil supprimé : **la même page 404**, même requête en base.
- Limite `PublicToken` : 30 requêtes par minute et par adresse ; `noindex` et `no-store` par `SecurityHeadersMiddleware` ; aucune ressource tierce. Le captcha après 100 codes introuvables par jour : JOI-043.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/RelationsTests.cs` `PagesPubliques_JetonRevoqueOuSupprimeCommeInconnu` et `Suppression_PagePubliqueCommeInconnue_…` : statut et **corps identiques** à ceux d’un jeton inconnu.
