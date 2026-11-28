# Intégrer WhatsApp et les SMS de vérification

Procédure complète, de la création des comptes à la mise en production, pour les deux canaux qui vérifient les numéros de téléphone :

- **WhatsApp** (canal principal) : l’utilisateur *envoie* un message contenant un code au numéro de Joignable ; Meta transmet ce message à notre webhook. Joignable n’envoie jamais de message WhatsApp.
- **SMS** (repli) : si un proche n’a pas WhatsApp, Joignable lui *envoie* un code à 6 chiffres par SMS. Trois fournisseurs sont branchés : **Twilio**, **Vonage** et **Infobip**. Un seul suffit.

Le second facteur du super administrateur (codes TOTP) ne demande aucun fournisseur : voir la [section 4](#4-second-facteur-du-super-administrateur-totp).

> Les écrans des consoles Meta, Twilio, Vonage et Infobip changent souvent de libellé. Les chemins ci-dessous décrivent l’état de fin 2026 ; si un menu a bougé, cherchez le terme entre guillemets dans la recherche de la console.

## Sommaire

1. [Ce qui coûte quoi](#1-ce-qui-coûte-quoi)
2. [WhatsApp Business Platform (Meta)](#2-whatsapp-business-platform-meta)
3. [SMS de repli : Twilio, Vonage ou Infobip](#3-sms-de-repli--twilio-vonage-ou-infobip)
4. [Second facteur du super administrateur (TOTP)](#4-second-facteur-du-super-administrateur-totp)
5. [Liste de contrôle de mise en production](#5-liste-de-contrôle-de-mise-en-production)

## 1. Ce qui coûte quoi

| Canal | Offre gratuite | Ce que Joignable consomme | À surveiller |
| --- | --- | --- | --- |
| WhatsApp (API Cloud de Meta) | Création du compte, numéro de test et réception des messages gratuits | Uniquement des messages **reçus** : Joignable ne répond jamais, il n’ouvre donc aucune conversation facturable | La grille tarifaire de Meta évolue (des changements sont annoncés pour octobre 2026) ; elle concerne les messages *envoyés* par l’entreprise. Vérifiez la [page des tarifs](https://developers.facebook.com/docs/whatsapp/pricing) si Joignable devait un jour répondre |
| SMS Twilio | Crédit d’essai (environ 15 $ à l’ouverture) | 1 SMS par vérification de repli | En essai : envoi aux seuls numéros vérifiés, préfixe « Sent from your Twilio trial account » |
| SMS Vonage | Crédit d’essai (2 € à l’ouverture) | idem | En mode démo : 10 numéros de test au plus, mention « démo » ajoutée aux SMS |
| SMS Infobip | Essai gratuit (quelques dizaines de SMS, 60 jours) | idem | En essai : envoi à votre propre numéro vérifié, expéditeur imposé (`InfoSMS` ou `ServiceSMS`) |

Garde-fous déjà dans Joignable : un SMS au plus par numéro et par jour, un plafond mensuel global (`SMS_MONTHLY_CAP`, 200 par défaut) et une alerte e-mail au super administrateur à 80 % du plafond.

Les offres gratuites servent à **tester**. Pour envoyer à n’importe quel numéro camerounais, il faut passer en compte payant chez le fournisseur choisi (carte bancaire, prépaiement) : comptez le prix d’un SMS vers le Cameroun, affiché dans la grille de chaque fournisseur.

## 2. WhatsApp Business Platform (Meta)

Ticket : [JOI-003](../../tickets/JOI-003-compte-whatsapp-business/). Fonctionnement côté code : [spécifications §6](../specifications-techniques.md).

### 2.1 Ce qu’il faut avant de commencer

- Un compte Facebook personnel (celui de la personne qui administre ; il ne sera jamais visible des utilisateurs).
- Un **numéro de téléphone dédié** à Joignable, qui reçoit les SMS ou appels de vérification de Meta. Il ne doit pas être utilisé dans l’application WhatsApp ou WhatsApp Business ; s’il l’est, supprimez d’abord ce compte WhatsApp dans l’application (Paramètres, Compte, Supprimer mon compte).
- Pour la production : le site en ligne en HTTPS (`https://<domaine>/webhooks/whatsapp` doit répondre) et la page `https://<domaine>/confidentialite`, exigée par Meta.
- Pour la vérification de l’entreprise : les documents de la structure porteuse (registre du commerce, statuts d’association, facture à l’adresse de la structure…), voir [JOI-007](../../tickets/JOI-007-validation-juridique/).

### 2.2 Créer le compte développeur et le portefeuille d’entreprise

1. Allez sur <https://developers.facebook.com>, connectez-vous avec le compte Facebook, puis **Commencer** (ou « Mes apps »). Acceptez les conditions, vérifiez votre numéro et votre e-mail.
2. Créez le portefeuille d’entreprise (anciennement « Business Manager ») sur <https://business.facebook.com> : **Créer un compte**, nom « Joignable » (ou le nom légal de la structure), e-mail professionnel.

### 2.3 Créer l’application Meta

1. Sur <https://developers.facebook.com/apps>, **Créer une app**.
2. Cas d’utilisation : **« Se connecter avec les clients via WhatsApp »** (ancien type « Business »).
3. Nom de l’app : « Joignable » ; e-mail de contact ; rattachez l’app au portefeuille d’entreprise créé en 2.2.
4. Dans le tableau de bord de l’app, ouvrez **WhatsApp → Configuration de l’API** (« API Setup »). Meta crée automatiquement :
   - un **compte WhatsApp Business** (WABA) ;
   - un **numéro de test** gratuit, avec son **identifiant de numéro** (`Phone number ID`, une suite de chiffres).

   Notez le numéro de test et son identifiant.

### 2.4 Récupérer le secret de l’application

**Paramètres de l’app → Général** (« App settings → Basic ») → **Clé secrète** → Afficher. C’est la clé de la signature `X-Hub-Signature-256` que Joignable vérifie sur chaque message : elle ne doit jamais être publiée.

Choisissez aussi un **jeton de vérification** (une chaîne aléatoire que vous inventez), par exemple :

```bash
openssl rand -base64 24
```

### 2.5 Essayer en local avec le numéro de test

Meta doit joindre votre machine en HTTPS : utilisez un tunnel gratuit, par exemple Cloudflare Tunnel (sans compte) :

```bash
cloudflared tunnel --url http://localhost:5080
```

Il affiche une adresse `https://xxxx.trycloudflare.com`. Puis, dans le dépôt, remplacez les valeurs de développement par les vôtres (secrets utilisateur, jamais dans un fichier versionné) :

```bash
dotnet user-secrets set "WhatsApp:AppSecret" "<clé secrète de l’app>" --project src/Joignable.Web
```

```bash
dotnet user-secrets set "WhatsApp:VerifyToken" "<jeton de vérification>" --project src/Joignable.Web
```

```bash
dotnet user-secrets set "WhatsApp:BusinessNumber" "<numéro de test en +E.164>" --project src/Joignable.Web
```

```bash
dotnet user-secrets set "WhatsApp:PhoneNumberId" "<Phone number ID>" --project src/Joignable.Web
```

Relancez l’application (`dotnet watch --project src/Joignable.Web` ou `scripts/dev-sans-docker.sh`), puis inscrivez le webhook comme en [2.6](#26-inscrire-le-webhook) avec l’adresse du tunnel : `https://xxxx.trycloudflare.com/webhooks/whatsapp`.

Test : inscrivez-vous sur <http://localhost:5080/inscription> avec votre vrai numéro ; la page affiche un code et un bouton « Ouvrir WhatsApp » vers le numéro de test. Envoyez le message tel quel : la page se débloque seule. Si Meta refuse le message, ajoutez votre numéro dans la liste des destinataires autorisés de la page « Configuration de l’API ».

> Avec ces secrets, le simulateur `/dev/whatsapp` signe ses messages avec votre vraie clé : il continue de fonctionner. Pour revenir à la simulation seule : `dotnet user-secrets clear --project src/Joignable.Web`.

### 2.6 Inscrire le webhook

1. **WhatsApp → Configuration** (« Configuration »), bloc **Webhook** → **Modifier**.
2. **URL de rappel** : `https://<domaine>/webhooks/whatsapp` (ou l’adresse du tunnel en local).
3. **Jeton de vérification** : le jeton choisi en 2.4.
4. **Vérifier et enregistrer**. Meta appelle `GET /webhooks/whatsapp` ; Joignable renvoie le défi si le jeton correspond. En cas d’échec, voir [2.9](#29-dépannage).
5. Toujours dans **Webhook**, **Gérer** les champs → abonnez-vous au champ **`messages`** (et à lui seul).

### 2.7 Passer en production

1. **Configurer les secrets sur le serveur** :

   ```bash
   printf '%s' '<clé secrète de l’app>' | sudo tee deploy/secrets/whatsapp_app_secret >/dev/null
   ```

   ```bash
   printf '%s' '<jeton de vérification>' | sudo tee deploy/secrets/whatsapp_verify_token >/dev/null
   ```

   (`scripts/install-prod.sh` a déjà créé un jeton de vérification : vous pouvez aussi reprendre celui-là dans Meta.)

2. **Ajouter le vrai numéro** : **WhatsApp → Configuration de l’API → Ajouter un numéro de téléphone** (ou dans le [Gestionnaire WhatsApp](https://business.facebook.com/wa/manage/phone-numbers/)).
   - **Nom d’affichage** : « Joignable ». Meta le vérifie (quelques heures à quelques jours) ; il doit correspondre au nom visible sur le site.
   - **Catégorie** : « Autre » ou « Services publics et associatifs » selon la structure.
   - Vérifiez le numéro par le code reçu en SMS ou en appel vocal.
   - Enregistrez le numéro sur l’API Cloud en définissant le **code PIN de vérification en deux étapes** (6 chiffres, à conserver dans le coffre des secrets).
3. **Vérifier l’entreprise** : **Paramètres de l’entreprise → Centre de sécurité → Démarrer la vérification**. Fournissez le nom légal, l’adresse, le numéro de téléphone et un document officiel de la structure. Comptez de quelques jours à deux semaines. Sans vérification, le numéro fonctionne mais reste soumis à des limites et le nom d’affichage n’est pas validé.
4. **Publier l’application** : en haut du tableau de bord, passez l’app du mode « Développement » au mode **« En ligne »** (« Live »). Meta demande l’URL de la politique de confidentialité : `https://<domaine>/confidentialite`.
5. **Renseigner `.env`** sur le serveur :

   ```
   WHATSAPP_PHONE_NUMBER_ID=<Phone number ID du vrai numéro>
   WHATSAPP_BUSINESS_NUMBER=+237<numéro>
   ```

   puis appliquez :

   ```bash
   sudo docker compose up -d
   ```

6. **Remplacer le numéro de test par le vrai** dans le webhook n’est pas nécessaire : le webhook est inscrit au niveau de l’application. Joignable ignore les messages adressés à un autre numéro que `WHATSAPP_PHONE_NUMBER_ID`.
7. **Moyen de paiement** : inutile tant que Joignable n’envoie aucun message WhatsApp. Meta peut le proposer ; vous pouvez l’ignorer.

### 2.8 Vérifier la mise en production

- Depuis un téléphone **Orange** puis un téléphone **MTN**, inscrivez-vous sur le site : le message WhatsApp envoyé débloque la page en quelques secondes.
- Dans le journal de l’application, une ligne « Message WhatsApp … » apparaît avec l’identifiant du message et son résultat, jamais son texte.
- Cochez les critères de [JOI-003](../../tickets/JOI-003-compte-whatsapp-business/description.md).

### 2.9 Dépannage

| Symptôme | Cause probable | Correction |
| --- | --- | --- |
| « Vérifier et enregistrer » échoue | Jeton différent, ou site injoignable en HTTPS | Comparez `deploy/secrets/whatsapp_verify_token` (sans retour à la ligne final) et le jeton saisi chez Meta ; testez `curl "https://<domaine>/webhooks/whatsapp?hub.mode=subscribe&hub.verify_token=<jeton>&hub.challenge=42"` : la réponse doit être `42` |
| Les messages arrivent mais sont rejetés (401 dans le journal) | Mauvaise clé secrète | Recopiez la clé de **Paramètres de l’app → Général** dans `whatsapp_app_secret`, puis `sudo docker compose up -d` |
| Rien n’arrive | Champ `messages` non abonné, ou app restée en mode « Développement » avec un expéditeur non autorisé | Revoyez 2.6 (étape 5) et 2.7 (étape 4) |
| Messages ignorés | `WHATSAPP_PHONE_NUMBER_ID` correspond à un autre numéro | Reprenez l’identifiant affiché dans « Configuration de l’API » |
| Le lien « Ouvrir WhatsApp » vise le mauvais numéro | `WHATSAPP_BUSINESS_NUMBER` | Corrigez `.env` |

## 3. SMS de repli : Twilio, Vonage ou Infobip

Ticket : [JOI-006](../../tickets/JOI-006-fournisseur-sms/). Le choix se fait par configuration (`SMS_PROVIDER`) ; les trois connecteurs sont dans `src/Joignable.Infrastructure/Messaging/SmsProviders.cs`.

### 3.1 Réglages communs

| Réglage (`.env` en production) | Configuration .NET | Twilio | Vonage | Infobip |
| --- | --- | --- | --- | --- |
| `SMS_PROVIDER` | `Sms:Provider` | `Twilio` | `Vonage` | `Infobip` |
| `SMS_ACCOUNT_ID` | `Sms:AccountId` | Account SID (`AC…`) | API key | — |
| secret `deploy/secrets/sms_secret` | `Sms:Secret` | Auth Token | API secret | API key |
| `SMS_SENDER` | `Sms:Sender` | numéro Twilio en +E.164 | nom alphanumérique, ex. `Joignable` | nom validé, ex. `Joignable` (vide : `InfoSMS`) |
| `SMS_BASE_URL` | `Sms:BaseUrl` | — | — | `https://xxxxx.api.infobip.com` |
| `SMS_MESSAGING_SERVICE_SID` | `Sms:MessagingServiceSid` | facultatif, remplace `SMS_SENDER` | — | — |
| `SMS_FALLBACK_ENABLED` | `Features:SmsFallbackEnabled` | `true` pour proposer le repli | | |
| `SMS_MONTHLY_CAP` | `Sms:MonthlyCap` | plafond mensuel global | | |

Au démarrage, l’application refuse de se lancer s’il manque un réglage pour le fournisseur choisi, avec un message qui le nomme.

**Essayer en local** (sans toucher aux fichiers versionnés) :

```bash
dotnet user-secrets set "Sms:Provider" "Twilio" --project src/Joignable.Web
```

```bash
dotnet user-secrets set "Sms:AccountId" "<identifiant>" --project src/Joignable.Web
```

```bash
dotnet user-secrets set "Sms:Secret" "<secret>" --project src/Joignable.Web
```

```bash
dotnet user-secrets set "Sms:Sender" "<expéditeur>" --project src/Joignable.Web
```

Relancez l’application, ouvrez <http://localhost:5080/dev/sms>, saisissez votre numéro dans **Envoyer un SMS de test** : la page indique si le fournisseur a accepté le message, ou pourquoi il l’a refusé. Pour revenir au simulateur :

```bash
dotnet user-secrets remove "Sms:Provider" --project src/Joignable.Web
```

**Mettre en production** : renseignez les variables dans `.env`, le secret dans `deploy/secrets/sms_secret`, `SMS_FALLBACK_ENABLED=true`, puis :

```bash
printf '%s' '<secret>' | sudo tee deploy/secrets/sms_secret >/dev/null
```

```bash
sudo docker compose up -d
```

**Particularité du Cameroun** : les opérateurs (Orange, MTN) filtrent ou réécrivent souvent les expéditeurs alphanumériques non enregistrés. Avant l’ouverture, demandez au fournisseur choisi l’enregistrement de l’expéditeur `Joignable` pour le Cameroun, et envoyez un SMS de test vers un numéro **Orange** et un numéro **MTN**.

### 3.2 Twilio

1. **Créer le compte** : <https://www.twilio.com/try-twilio>. Prénom, nom, e-mail, mot de passe ; confirmez l’e-mail puis votre numéro de téléphone (code par SMS). Aucune carte bancaire n’est demandée pour l’essai.
2. **Répondre au questionnaire d’accueil** : produit « SMS », objectif « Alerts & notifications » ou « Verification », langage « Other / no code ».
3. **Récupérer les identifiants** : page d’accueil de la [console](https://console.twilio.com), bloc **Account Info** :
   - **Account SID** (`AC…`) → `SMS_ACCOUNT_ID` ;
   - **Auth Token** (Afficher) → `deploy/secrets/sms_secret`.
4. **Obtenir un expéditeur** : bloc **Get a trial phone number** → un numéro américain est attribué gratuitement → `SMS_SENDER` (format `+1…`).
5. **Autoriser le Cameroun** : **Messaging → Settings → Geo permissions** → cochez **Cameroon (+237)** → **Save**. Sans cela, les envois vers +237 sont refusés.
6. **Vérifier les destinataires de test** (compte d’essai) : **Phone Numbers → Manage → Verified Caller IDs → Add a new Caller ID**, saisissez chaque numéro qui recevra des SMS de test et entrez le code reçu.
7. **Tester** avec `/dev/sms` (3.1). Le SMS arrive préfixé par « Sent from your Twilio trial account ».
8. **Passer en production** : **Upgrade** dans la console, ajoutez une carte et un premier crédit. Les restrictions d’essai (destinataires vérifiés, préfixe) disparaissent. Pour un expéditeur `Joignable` au lieu d’un numéro américain, consultez la page « Cameroon : SMS guidelines » de Twilio (support des expéditeurs alphanumériques et enregistrement éventuel) ; si c’est possible, créez un **Messaging Service** (Messaging → Services) avec cet expéditeur et renseignez son identifiant `MG…` dans `SMS_MESSAGING_SERVICE_SID`.

### 3.3 Vonage

1. **Créer le compte** : <https://dashboard.nexmo.com/sign-up> (Vonage API, ancien Nexmo). E-mail, mot de passe, confirmation de l’e-mail puis du téléphone. Le compte démarre en **mode démo** avec un crédit offert.
2. **Récupérer les identifiants** : en haut du [tableau de bord](https://dashboard.nexmo.com) :
   - **API key** → `SMS_ACCOUNT_ID` ;
   - **API secret** → `deploy/secrets/sms_secret`.
3. **Ajouter les numéros de test** (mode démo) : **Numbers → Test numbers** (ou le bandeau « Add test numbers »), jusqu’à 10 numéros, chacun confirmé par un code.
4. **Expéditeur** : `SMS_SENDER=Joignable` (11 caractères au plus, lettres et chiffres).
5. **Tester** avec `/dev/sms`. En mode démo, Vonage ajoute une mention au texte.
6. **Passer en production** : **Billing & payments → Add payment method**, puis un premier rechargement : le mode démo est levé. Vérifiez dans **Pricing → SMS** le prix vers le Cameroun et, auprès du support, la prise en charge de l’expéditeur alphanumérique.

Note : en cas d’erreur (crédit épuisé, numéro non autorisé…), Vonage répond « 200 OK » avec un statut d’erreur dans le corps ; Joignable le détecte et traite l’envoi comme un échec.

### 3.4 Infobip

1. **Créer le compte** : <https://www.infobip.com/signup>. E-mail, mot de passe, puis vérification du numéro de téléphone par code. L’essai gratuit démarre automatiquement.
2. **Récupérer les identifiants** : page d’accueil du [portail](https://portal.infobip.com) :
   - **Base URL** (`https://xxxxx.api.infobip.com`) → `SMS_BASE_URL` ;
   - **API key** (ou **Developer Tools → API keys → Create API key**, avec au moins le droit « sms:message:send ») → `deploy/secrets/sms_secret`. `SMS_ACCOUNT_ID` reste vide.
3. **Expéditeur** : pendant l’essai, laissez `SMS_SENDER` vide (Joignable utilise `InfoSMS`) ou mettez l’expéditeur de test indiqué dans le portail (`ServiceSMS` sur certains comptes).
4. **Tester** avec `/dev/sms`, vers le numéro vérifié à l’inscription (seul destinataire autorisé pendant l’essai).
5. **Passer en production** : **Upgrade** depuis le portail (ou contact commercial) ; demandez l’enregistrement de l’expéditeur `Joignable` pour le Cameroun, puis mettez `SMS_SENDER=Joignable`. Infobip a une présence directe en Afrique et des accords opérateurs, utile pour la délivrabilité au Cameroun.

### 3.5 Lequel choisir ?

| Critère | Twilio | Vonage | Infobip |
| --- | --- | --- | --- |
| Inscription | Immédiate, sans carte | Immédiate, sans carte | Immédiate, sans carte |
| Essai | Le plus généreux | Crédit faible mais suffisant pour tester | Peu de SMS, vers votre seul numéro |
| Expéditeur `Joignable` | Selon les règles du pays (voir leur page Cameroun) | Oui en général, à confirmer | Oui après enregistrement |
| Paiement | Carte bancaire | Carte bancaire | Carte ou facture (commercial) |

Recommandation pour le pilote : commencer avec **Twilio** pour la simplicité de l’essai, comparer la délivrabilité Orange et MTN avec **Infobip** avant l’ouverture, et consigner le choix dans `tickets/JOI-006-fournisseur-sms/decisions.md`.

## 4. Second facteur du super administrateur (TOTP)

Aucun compte tiers : le second facteur repose sur des codes à 6 chiffres générés par une application gratuite sur le téléphone du super administrateur (Aegis, 2FAS, Google Authenticator, Microsoft Authenticator…).

1. En production, à la première connexion à `/admin`, Joignable affiche un QR code : scannez-le avec l’application, saisissez le code affiché.
2. Rangez les **codes de secours** affichés une seule fois dans le coffre des secrets.
3. En développement, le second facteur est **désactivé par défaut** (`Admin:RequireSecondFactor=false` dans `appsettings.Development.json`) ; ce réglage est refusé au démarrage hors développement. Pour tester le vrai parcours en local :

   ```bash
   Admin__RequireSecondFactor=true dotnet watch --project src/Joignable.Web
   ```

   et lisez les codes sur <http://localhost:5080/dev/otp>.

## 5. Liste de contrôle de mise en production

- [ ] Portefeuille d’entreprise Meta créé et entreprise vérifiée.
- [ ] App Meta en mode « En ligne », politique de confidentialité renseignée.
- [ ] Vrai numéro ajouté, nom d’affichage approuvé, PIN à deux étapes rangé dans le coffre.
- [ ] Webhook `https://<domaine>/webhooks/whatsapp` vérifié, champ `messages` abonné.
- [ ] `whatsapp_app_secret` et `whatsapp_verify_token` dans `deploy/secrets/`, `WHATSAPP_PHONE_NUMBER_ID` et `WHATSAPP_BUSINESS_NUMBER` dans `.env`.
- [ ] Inscription réussie depuis un numéro Orange et un numéro MTN.
- [ ] Fournisseur SMS choisi, compte passé en payant, expéditeur enregistré pour le Cameroun.
- [ ] `SMS_PROVIDER`, `SMS_SENDER`, `SMS_ACCOUNT_ID` / `SMS_BASE_URL` dans `.env`, `sms_secret` rempli, `SMS_FALLBACK_ENABLED=true`.
- [ ] SMS de repli reçu sur un numéro Orange et un numéro MTN (bouton « Pas de WhatsApp ? Recevoir un code par SMS » sur une invitation de proche).
- [ ] `SMS_MONTHLY_CAP` ajusté au budget ; l’alerte à 80 % arrive bien par e-mail.
- [ ] Second facteur du super administrateur enrôlé, codes de secours rangés.
- [ ] Copie de `deploy/secrets/` mise à jour dans le coffre hors du serveur.
