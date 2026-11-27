# Implémentation

## Ce qui a été fait

- Table `Profiles` créée par JOI-014 ; ajouts : `RegeneratePublicIdentifiers`, `SetShowFirstName`, `Delete`, `DisplayCode`, `NormalizeShortCode`.
- `/profil` (`Pages/Profile/Index`) : salutation, carte « Mon code » (QR en image `data:`, code `JN-XXXX-XXXX`), « Imprimer l’autocollant », « Partager mon code » (partage natif, repli copie, lien `/c/{code}` sans JavaScript), proches par priorité avec statut, « + Ajouter un proche », « Créer un nouveau code » (révocation du QR et du code).
- Barre d’onglets du titulaire (`Shared/_TabBar.cshtml`) : Profil, Proches, Journal (pastille des notifications non lues), Réglages. L’accueil d’un titulaire connecté mène à `/profil`.
- Autorisation sur la ressource : toutes les pages passent par l’identifiant de la session (`ClaimsExtensions.Id`), jamais par un paramètre d’URL ; `RelationService.FindOwnedAsync` vérifie le profil propriétaire.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/RelationsTests.cs` : `Profil_AfficheCodeQrEtProchesParPriorite`, `ProcheDUnAutreTitulaire_Introuvable`, `PagesPubliques_JetonRevoqueOuSupprimeCommeInconnu` (régénération).
- Écran à 360 px, axe-core : contrôlé par le parcours Playwright de bout en bout (`tests/Joignable.E2E/EndToEndTests.cs`).
