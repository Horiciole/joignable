# Implémentation

## Ce qui a été fait

- Textes provisoires `src/Joignable.Web/Legal/cgu.md`, `confidentialite.md`, `consentement-proche.md` (version 1, **brouillons**), repris du cahier des charges §10 et §11 : finalité unique, 18 ans minimum, obligations du demandeur, journal, sanctions, **accès du super administrateur pendant le lancement** (CGU, article 7), données, base légale, durées proposées, droits. Copiés à la publication (`Joignable.Web.csproj`).
- `src/Joignable.Web/Legal/LegalDocuments.cs` : lecture de l’en-tête, empreinte, rendu Markdig ; `PublishConsentDocumentsAsync` au démarrage, après les migrations (`Program.cs`).
- `src/Joignable.Application/Consents/ConsentService.cs` : `EnsurePublishedAsync` (refus d’un texte modifié sans nouvelle version), `AcceptAsync` (version affichée = dernière version, sinon refus ; preuve WhatsApp, SMS ou Web ; enregistré avec l’unité de travail de l’appelant, pour l’inscription et le consentement des proches), `MissingAsync`.
- Pages :
  - `/cgu`, `/confidentialite`, `/consentement-proche` (`Pages/Legal/Document.cshtml`) : version, date, bandeau de brouillon ;
  - `/cgu/accepter` (`Pages/Legal/Accept.cshtml`) : liens vers les textes, versions affichées en champs cachés, case à cocher obligatoire ;
  - liens dans le pied de page ; connexion (`VerifyLogin`) renvoyée vers `/cgu/accepter` si une acceptation manque.
- CSS : `.check` (case à cocher avec un long libellé), `.legal` (titres, listes, tableau défilant sans faire déborder la page).
- Dépendance : Markdig 1.5.1.

## Comment c’est vérifié

- Tests d’intégration `ConsentTests` (base propre) :
  - les trois pages affichent titre, version, date et bandeau de brouillon ; les CGU mentionnent l’accès du super administrateur ;
  - **l’empreinte enregistrée est le SHA-256 du fichier affiché**, recalculée dans le test depuis le fichier du dépôt ;
  - une empreinte différente pour une version publiée est refusée (« Augmentez sa version ») ;
  - connexion sans acceptation → `/cgu/accepter` ; case non cochée → rien d’enregistré ; acceptation → deux `ConsentRecord` (preuve `Web`), retour à l’adresse demandée ; connexion suivante → plus de détour ;
  - **version 2 des CGU publiée pendant la lecture** : l’acceptation de la version 1 affichée est refusée et rien n’est enregistré ; la connexion suivante redemande ; l’acceptation de la version 2 est liée à son document.
- `LoginTests` : les comptes de test acceptent les textes en vigueur (`AcceptLatestTextsAsync`).
- Playwright `LegalPagesTests` : les trois textes à 360 px, sans débordement ni erreur axe-core.
- `dotnet publish` : le dossier `Legal/` est bien dans la sortie (image Docker).
