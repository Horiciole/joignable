# Implémentation

## Ce qui a été fait

- Domaine : `Profiles/Profile.cs` (noms nettoyés et normalisés sans accents ni majuscules, 80 caractères au plus, jeton public, code court, options). Migration `Profils` : table `Profiles`, index uniques `UserId`, `PublicToken`, `ShortCode`, index `(LastNameNormalized, FirstNameNormalized, CityNormalized)` pour JOI-032.
- Application :
  - `Users/RegistrationService.cs` : `StartAsync` (vérification `Register`), `CompleteAsync` dans une transaction : vérification utilisée une fois et pour le bon numéro, numéro déjà inscrit, e-mail déjà pris, code d’invitation consommé atomiquement (si `RegistrationOpen` est faux), CGU et confidentialité acceptées dans les versions affichées, compte (`Holder`, numéro vérifié, e-mail chiffré), profil.
  - `IUnitOfWork.InTransactionAsync`, `VerificationService.StatusAsync`, `IProfileRepository`.
- Web :
  - `/inscription` (`Pages/Account/Register`) : code d’invitation (masqué si `RegistrationOpen`), numéro, prénom, nom, ville (Yaoundé par défaut), e-mail facultatif, « Afficher mon prénom sur ma page publique », acceptation des textes avec leurs versions ; limite `VerificationStart` (20 par heure et par adresse) et plafond de 5 vérifications par heure et par numéro.
  - `/inscription/verifier` (`Pages/Account/VerifyRegistration`) : attente, `/inscription/verifier/statut`, création, session ouverte (30 jours), messages pour chaque cas.
  - `Pages/Account/_WhatsAppWaiting.cshtml` : attente commune à la connexion et à l’inscription.

## Comment c’est vérifié

- Tests d’intégration `RegistrationTests` :
  - parcours complet : compte `Holder` vérifié, e-mail normalisé et chiffré, profil (noms nettoyés et normalisés, jeton de 22 caractères, code de 8 signes), deux consentements, code d’invitation consommé, session ouverte ;
  - **numéro déjà inscrit** : même parcours jusqu’à la preuve, puis message neutre ; un seul compte ; le second code d’invitation reste valable ;
  - code d’invitation absent ou inconnu, conditions non acceptées : refus ;
  - **même code utilisé par deux inscriptions simultanées** : une seule réussit, rien n’est créé pour l’autre ;
  - inscription ouverte : pas de champ de code ; e-mail déjà utilisé : rien n’est créé, le code reste valable.
- `ProfileTests` (normalisation, nettoyage, longueurs).
- Playwright `tests/Joignable.E2E/RegistrationTests.cs` à 360 × 640, avec le simulateur : **avec JavaScript** (la page d’attente se débloque seule, axe-core sans violation, pas de débordement) et **sans JavaScript** (bouton « J’ai envoyé le message »). Lancé avec l’inscription ouverte, puis fermée avec deux codes créés par `invitations creer`.
