# Implémentation

## Ce qui a été fait

- Domaine : `Verification.ConsumedAt` et `TryConsume(now, maxAge)` ; migration `VerificationUtilisee` (colonne nullable, rétrocompatible).
- Application (`src/Joignable.Application/Users/`) :
  - `LoginService` : `StartAsync` (vérification `Login`, avec ou sans compte), `StatusAsync` (pour l’interrogation), `CompleteAsync` (utilisation unique, compte absent, compte suspendu, `RecordLogin`).
  - `UserSessions` : `SignOutEverywhereAsync` (nouvelle `SecurityStamp`) et `ChangeStatusAsync` (suspension, bannissement ; servira à JOI-041), qui vident le cache par `IUserSessionInvalidator`.
- Web :
  - `Account/Sessions.cs` : `SessionPolicy` (durée par rôle), `SessionSignIn` (revendications identifiant, rôles, `SecurityStamp` ; `ExpiresUtc`, `AllowRefresh`), `SessionValidator` (événement `OnValidatePrincipal` : compte existant, actif, même empreinte ; cache d’une minute ; sinon session rejetée et cookie effacé).
  - `Account/PendingVerification.cs` : cookie de la vérification en cours ; `Account/WhatsAppLink.cs` : lien `wa.me` avec le message pré-rempli (`WhatsApp:BusinessNumber`).
  - Pages `Pages/Account/` :
    - `/connexion` : numéro (normalisé, indicatif camerounais par défaut), plafond de 5 vérifications par heure et par numéro ; limite `VerificationStart` de 20 créations par heure et par adresse (les affichages ne comptent pas) ;
    - `/connexion/verifier` : code affiché, bouton « Ouvrir WhatsApp », bouton « J’ai envoyé le message » (fonctionne sans JavaScript) ; `/connexion/verifier/statut` renvoie `pending`, `verified` ou `ended` ;
    - `/deconnexion` : cet appareil, ou tous les appareils.
  - Adresse de retour (`retour`) : seulement un chemin local (ni `//`, ni `/\`, ni adresse absolue).
  - `wwwroot/js/site.js` : interrogation toutes les 3 secondes pendant 30 minutes au plus, envoi automatique du formulaire dès que le message est reçu ou que la vérification se termine.
  - `WebSetup.cs` : événements du cookie, cache mémoire, limite de débit, encodeur HTML.

## Comment c’est vérifié

- Tests d’intégration `LoginTests` (base propre, `TimeProvider` réglable, cookies `Secure` sur `https://localhost`) :
  - parcours complet : code affiché, statut `pending`, « J’ai envoyé le message » trop tôt → explication, message WhatsApp → `verified` → session ouverte, `LastLoginAt` renseigné ;
  - numéro sans compte : même parcours, puis message neutre, pas de session ;
  - cookie de vérification rejoué dans un autre navigateur après la connexion → refusé ;
  - **expiration par rôle** : titulaire prolongé à chaque visite puis expiré après 31 jours d’inactivité ; demandeur expiré 13 h après la connexion malgré l’activité ; super administrateur expiré après 2 h ;
  - **suspension** effective à la requête suivante, et reconnexion refusée ;
  - **déconnexion de tous les appareils** : les autres sessions tombent ; déconnexion simple : l’autre appareil reste connecté ;
  - adresses de retour hostiles ramenées à `/` ; 21ᵉ création de vérification depuis la même adresse → `429`.
  - Contre-épreuve : avec `AllowRefresh = true`, les tests demandeur et super administrateur échouent.
- `SessionPolicyTests` (durée la plus stricte) ; `EntityTests.Verification_UtiliseeUneSeuleFoisEtSeulementApresReussite`.
- Playwright `tests/Joignable.E2E/LoginTests.cs` (application en `Development`) : à 360 px, sans erreur axe-core ni débordement ; la page d’attente détecte seule le message envoyé par le simulateur.
