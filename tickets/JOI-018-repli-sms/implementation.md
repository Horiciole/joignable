# Implémentation

## Ce qui a été fait

- `Application/Verifications/SmsFallbackService.cs` : remplace la vérification WhatsApp en cours par une vérification **SMS** (même usage, même sujet, même numéro attendu ; code à 6 chiffres en empreinte, 10 minutes, 5 essais) ; un SMS par numéro et par jour ; plafond mensuel global `Sms:MonthlyCap` ; au plafond, refus et notification aux super administrateurs ; alerte aussi à 80 %. Un code juste a les mêmes effets qu’un message WhatsApp (`IVerificationEffect`).
- Fournisseurs (`Sms:Provider`) : `None` (production tant que JOI-006 n’a rien choisi) et **`Simulated`** (`Infrastructure/Messaging/SimulatedSmsSender.cs` : rien ne part, les 100 derniers SMS sont lisibles sur **`/dev/sms`**). `Simulated` est refusé au démarrage en production.
- Pages d’attente (connexion, inscription, proche) : « Pas de WhatsApp ? Recevoir un code par SMS » puis saisie du code (`Account/SmsFallback.cs`, `Pages/Account/_SmsFallback.cshtml`). Le numéro saisi est gardé dans le cookie chiffré de la vérification.
- Interrupteur `Features:SmsFallbackEnabled` (vrai en développement).
- `IUserRepository.ListByRoleAsync`, `IVerificationRepository.CountSmsSinceAsync`.

## Comment c’est vérifié

- `tests/Joignable.Web.IntegrationTests/SmsFallbackTests.cs` : connexion par SMS (code faux refusé, code juste connecte) ; un SMS par numéro et par jour ; **plafond mensuel atteint : refus, la page WhatsApp reste utilisable, le super administrateur est prévenu** ; proche sans WhatsApp validé par SMS (`ValidatedVia = Sms`, consentement preuve SMS) ; interrupteur désactivé : pas de bouton.
