# Implémentation

## Ce qui a été fait

- Application (`src/Joignable.Application/Verifications/`) :
  - `VerificationCode.cs` : codes de 8 signes affichés `ABCD-EFGH` ; `ExtractCandidates` relève dans le texte reçu chaque groupe de 8 lettres ou chiffres (tirets ignorés, minuscules acceptées) et chaque paire de groupes voisins qui fait 8 (« ABCD EFGH »), au plus 10.
  - `VerificationService.cs` : ouverture d’une vérification WhatsApp (30 minutes, empreintes du numéro et du code), plafond de 5 par numéro et par heure ; renvoie le code en clair une seule fois. Servira à JOI-014, JOI-016, JOI-024 et JOI-030.
  - `WhatsAppInboundProcessor.cs` : idempotence par `ProviderMessageId`, normalisation E.164 de l’expéditeur (WhatsApp l’envoie sans « + »), recherche des vérifications ouvertes par empreinte du numéro, comparaison des codes candidats à temps constant (`ISecretHasher.Verify`). Bon code : `Verified` puis effets de l’usage ; mauvais code : un essai sur la plus récente (échec au 5ᵉ) ; aucune vérification ouverte (cas du bon code depuis un autre numéro) : rien. Renvoie une issue (`InboundOutcome`), seule information journalisée.
  - `IVerificationEffect.cs` : point d’extension par usage (`Purpose`), appelé dans la même unité de travail. Aucun effet n’est encore enregistré : chaque ticket d’usage ajoutera le sien.
- Infrastructure (`src/Joignable.Infrastructure/WhatsApp/`) :
  - `WhatsAppOptions.cs` : `AppSecret`, `VerifyToken` (secrets), `PhoneNumberId` (filtre facultatif des messages adressés à un autre numéro du compte), `BusinessNumber` (lien `wa.me`).
  - `WhatsAppSignature.cs` : `sha256=` + HMAC-SHA256 hexadécimal du corps brut, comparaison `FixedTimeEquals` ; refus si le secret n’est pas configuré.
  - `WhatsAppPayload.cs` : lecture de `entry[].changes[].value.messages[]` (`id`, `from`, `text.body`), profondeur JSON limitée, accusés (`statuses`) et JSON inattendu ignorés sans exception.
- Web (`src/Joignable.Web/Webhooks/WhatsAppWebhook.cs`) :
  - `GET /webhooks/whatsapp` : renvoie `hub.challenge` si `hub.mode=subscribe` et le jeton correspond (comparaison à temps constant), sinon `403`.
  - `POST /webhooks/whatsapp` : `Content-Length` > 256 Ko → `401` ; lecture bornée du corps (`401` au-delà) ; signature vérifiée avant toute lecture du JSON ; une portée DI par message ; `DbUpdateException` (livraisons simultanées : index unique `ProviderMessageId` ou jeton `xmin`) traitée comme « déjà traité » ; toujours `200` pour un appel signé.
  - Pages d’erreur HTML désactivées sur ce point d’accès, pas de jeton antifalsification (appel serveur à serveur).
  - Journaux : `Message WhatsApp {ProviderMessageId} : {Outcome}` et `Webhook WhatsApp refusé : {Raison}`, rien d’autre.
- `WebSetup.cs`, `Policies.cs` : limite de débit globale `WhatsAppWebhook`, 600 par minute.
- Configuration : section `WhatsApp` dans `appsettings.json` (vide), valeurs publiques de développement dans `appsettings.Development.json` ; secrets `whatsapp_app_secret` (fichier vide créé par `install-prod.sh`, à remplir avec le secret Meta) et `whatsapp_verify_token` (généré) dans `compose.yaml` et `deploy/secrets/README.md` ; `WHATSAPP_PHONE_NUMBER_ID` et `WHATSAPP_BUSINESS_NUMBER` dans `.env.example`.
- Tests : `JoignableFactory` fixe ses clés une fois par instance, pour qu’un hôte dérivé (`WithWebHostBuilder`) partage les empreintes de l’hôte principal.

## Comment c’est vérifié

- Tests unitaires `Joignable.Domain.Tests/Verifications/WhatsAppParsingTests.cs` : extraction des codes, signature (valide, absente, mal formée, mauvais algorithme, secret vide), lecture du JSON (messages texte et non textuels, accusés, autre `phone_number_id`, JSON invalide).
- Tests d’intégration `Joignable.Web.IntegrationTests/WhatsAppWebhookTests.cs` :
  - bon code depuis le bon numéro → `Verified` avec l’identifiant du message ;
  - signature invalide, absente, ou corps modifié après signature → `401`, vérification inchangée ;
  - corps de plus de 256 Ko, même signé → `401` ;
  - message rejoué (4 livraisons simultanées puis une 5ᵉ) → traité une fois, aucun essai compté ;
  - bon code depuis un autre numéro → ignoré, aucun essai compté ;
  - mauvais code depuis le bon numéro → essai compté, `Failed` au 5ᵉ, le bon code n’y peut plus rien ;
  - effet de l’usage appelé ; plafond de 5 vérifications par heure ;
  - `hub.challenge` renvoyé seulement avec le bon jeton ;
  - journaux capturés (puits Serilog) : identifiant du message présent, ni numéro, ni texte, ni code.
