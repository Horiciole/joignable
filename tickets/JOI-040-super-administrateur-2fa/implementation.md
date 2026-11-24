# Implémentation

## Ce qui a été fait

- Domaine : `User.TotpLastStep` et `TryUseTotpStep` ; `Users/RecoveryCode.cs`. Migration `SecondFacteur` : colonne `Users.TotpLastStep`, table `RecoveryCodes` (index unique `(UserId, CodeHash)`, suppression en cascade).
- Application :
  - `Abstractions/Security.cs` : `ITotp`, `ISuperAdminDirectory`.
  - `Users/SecondFactorService.cs` : enrôlement (secret chiffré par `UserContacts`, nouvelle empreinte de sécurité, 10 codes de secours), vérification (TOTP non rejoué, sinon code de secours), verrouillage ; chaque geste dans `AdminAuditLog` (`SecondFactorEnrolled`, `SecondFactorVerified`, `RecoveryCodeUsed`, `SecondFactorLocked`).
  - `Users/LoginService.cs` : création du compte d’un numéro désigné, attribution ou retrait du rôle à chaque connexion.
- Infrastructure : `Security/TotpService.cs` (Otp.NET, 6 chiffres, 30 s, un pas d’écart toléré), `Security/SuperAdminDirectory.cs` (`AdminOptions` validées au démarrage, comparaison à temps constant), `RecoveryCodeRepository`.
- Web :
  - `Account/SecondFactor.cs` : redirection des super administrateurs sans second facteur, `[RequireRecentSecondFactor]`, filtre `AdminNetworkFilter` (`Admin:AllowedNetworks`, 404 ailleurs, aussi pour la page du code), `SessionInfo`.
  - `Account/Sessions.cs` : `SignInAsync` accepte l’heure du second facteur et l’échéance à conserver.
  - `Pages/Account/SecondFactor.cshtml` (`/compte/second-facteur`) : enrôlement (QR code, clé lisible, secret en attente chiffré et limité à 15 minutes dans le formulaire), codes de secours, saisie du code.
  - `Pages/Admin/Index.cshtml` (`/admin`) : e-mails en attente, e-mails abandonnés de la semaine, codes de secours restants, dix dernières actions d’administration.
  - `WebSetup.cs` : politique `RequireSuperAdminRole`, limite de 30 requêtes par minute sur le dossier `/Admin` et la page du code.
  - Commande `admin empreinte <numéro>`.
- Configuration : section `Admin` ; `SUPER_ADMIN_PHONE_HASH`, `SUPER_ADMIN_BACKUP_PHONE_HASH`, `ADMIN_ALLOWED_NETWORK` dans `.env.example`, `compose.yaml` et `docs/installation.md`.

## Comment c’est vérifié

- Tests d’intégration `AdminTests` (base propre, horloge réglable, codes calculés avec Otp.NET) :
  - numéro désigné sans compte : connexion, puis `/admin` → page d’enrôlement ;
  - code faux à l’enrôlement refusé et `/admin` toujours fermé ; bon code → 10 codes de secours, `/admin` ouvert, `SecondFactorEnrolled` journalisé ;
  - connexion suivante : code exigé ; **le même code rejoué dans une autre session est refusé** ;
  - code de secours accepté une seule fois (même en minuscules) ;
  - cinq codes faux → session coupée, `SecondFactorLocked` ;
  - titulaire ordinaire : `/admin` → 403, et pas d’accès à la page du code ;
  - numéro retiré de la configuration : rôle perdu à la connexion suivante ;
  - valider le second facteur 90 minutes après la connexion ne prolonge pas la session au-delà de 2 heures ;
  - liste blanche configurée : `/admin` et la page du code répondent 404 ;
  - 31ᵉ requête sur `/admin` dans la minute → 429 ;
  - `IsRecent` : 14 minutes oui, 16 minutes non.
- `LoginTests.SuperAdministrateur_DeuxHeuresAbsolues` désigne maintenant le numéro par la configuration.
- À la main en développement : `admin empreinte`, connexion par le simulateur, page d’enrôlement à 360 px : QR code affiché sous la CSP, pas d’erreur console, pas de débordement.
