# Implémentation

## Ce qui a été fait

- Liste de contrôle remplie : [`liste-de-controle.md`](liste-de-controle.md) (26 points : 22 vérifiés avec leur preuve, 2 acceptés avec réserve, 2 hors code).
- `tests/Joignable.Web.IntegrationTests/SecurityReviewTests.cs` : **parcours complet avec capture du journal technique** (inscription, proche, demande, révélation) sans numéro, e-mail ni code ; cookie de session (`__Host-`, `Secure`, `HttpOnly`, `SameSite=Lax`) ; `no-store` sur la révélation, l’export et la page publique ; toutes les pages privées renvoient à la connexion sans session ; un demandeur sans profil n’accède pas aux pages du titulaire.
- Dépendances : aucun paquet vulnérable ; ImageSharp 3.1 écartée pour ses vulnérabilités connues.

## Comment c’est vérifié

- `SecurityReviewTests` (10 tests) et les tests cités dans la liste de contrôle.
