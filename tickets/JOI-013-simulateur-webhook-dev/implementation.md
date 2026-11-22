# Implémentation

## Ce qui a été fait

Les deux variantes du périmètre ont été faites : la page pour essayer à la main, le script pour le terminal.

- `src/Joignable.Infrastructure/WhatsApp/WhatsAppPayload.cs` : `BuildTextMessage(numéro, texte, identifiant)` produit un corps au format de Meta ; partagé par la page, les tests d’intégration et les tests Playwright. La signature vient de `WhatsAppSignature.Compute` (JOI-012).
- `src/Joignable.Web/Pages/Dev/WhatsApp.cshtml(.cs)` : page `/dev/whatsapp`, `404` hors `Development` (même règle que `/dev/composants`) :
  - « Ouvrir une vérification de test » : ouvre une vérification par `VerificationService` pour le numéro et l’usage choisis, et pré-remplit le texte avec le code (« Joignable : mon code est ABCD-EFGH ») ;
  - « Envoyer le message » : signe le corps avec `WhatsApp:AppSecret` et l’envoie **par HTTP** au webhook de l’instance (`IHttpClientFactory`), donc par le même chemin que Meta (taille, signature, limite de débit) ; affiche le code de réponse.
  - Pas de redirection après envoi (écart assumé à la convention, page de développement) : le formulaire reste rempli pour enchaîner les essais.
- `scripts/simulate-whatsapp.sh <numéro> <texte> [url]` : corps construit avec `jq`, signature `openssl dgst -sha256 -hmac`, envoi `curl` ; secret de développement par défaut, `JOIGNABLE_WHATSAPP_SECRET` et `JOIGNABLE_URL` pour une autre instance ; code de sortie non nul si la réponse n’est pas `200`.
- `tests/Joignable.E2E/WhatsAppSimulator.cs` : envoi d’un message signé à l’application lancée, pour les parcours Playwright (JOI-014 et suivants). Le projet E2E référence désormais `Joignable.Infrastructure`.
- CSS : `.notice` coupe les mots longs (`overflow-wrap: anywhere`) ; un identifiant de message faisait déborder l’écran à 360 px.
- `docs/installation.md` : page et script dans « Lancer l’application », secret dans « Tests ».

## Comment c’est vérifié

- Test d’intégration `FoundationTests.PagesDeDeveloppement_InvisiblesHorsDeveloppement` : `/dev/whatsapp` répond `404` hors développement.
- Tests Playwright `tests/Joignable.E2E/WhatsAppSimulatorTests.cs` (application en `Development`) : requête signée acceptée ; sur la page à 360 px, ouverture d’une vérification puis envoi → « réponse 200 », sans débordement ni erreur axe-core.
- À la main, application en `Development` sur la base de `compose.dev.yaml` :
  - page : vérification `Register` passée à `Verified` avec l’identifiant `wamid.sim.…` ;
  - script : `200` pour un message signé, `401` (code de sortie 1) avec un mauvais secret ;
  - journaux de la console (niveau `Debug`) : ni numéro, ni texte, ni code.
