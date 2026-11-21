# Implémentation

## Ce qui a été fait

- `src/Joignable.Domain/Users/User.cs` : propriété `PreviousLoginAt` ; méthode `RecordLogin(DateTimeOffset now)` qui décale `LastLoginAt` vers `PreviousLoginAt` avant d’écrire la nouvelle valeur.
- Migration `AddPreviousLoginAt` : colonne `timestamptz` nullable (rétrocompatible).
- `src/Joignable.Application/Auth/LoginService.cs` : appel de `RecordLogin` après une vérification `Login` réussie, avec `IClock`.
- `src/Joignable.Web/Pages/Settings/Index.cshtml` : ligne « Dernière connexion », convertie avec `CameroonTime.ToLocal`, ou « Première connexion sur ce compte » si la valeur est nulle.

## Comment c’est vérifié

- Test unitaire `UserTests.RecordLogin_DecaleLaConnexionPrecedente`.
- Test d’intégration `SettingsPageTests.AfficheLaConnexionPrecedenteEnHeureDuCameroun` (horloge figée à 05:30 UTC → « 06 h 30 »).
- Vérifié à la main à 360 px.
