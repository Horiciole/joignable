# Installation de Joignable

Ce guide couvre deux cas : un **poste de développement** et un **serveur de production** (ou de recette). Les deux scripts ciblent Ubuntu 22.04 et 24.04 et sont idempotents : on peut les relancer sans risque.

| | Développement | Production |
| --- | --- | --- |
| Script | `scripts/install-dev.sh` | `scripts/install-prod.sh` |
| Lancement | utilisateur normal (sudo demandé au besoin) | root (`sudo`) |
| Application | `dotnet run` / `dotnet watch` sur la machine | conteneur Docker derrière Caddy |
| Base | PostgreSQL en conteneur, publié sur `127.0.0.1:5432` (ou le premier port libre suivant) | PostgreSQL en conteneur, sur un réseau interne sans port publié |
| Fichier Compose | `compose.dev.yaml` | `compose.yaml` |
| Configuration | `appsettings.Development.json` (clés de dev publiques) | `.env` + fichiers de `deploy/secrets/` |

---

## 1. Poste de développement

### 1.1 Installation automatique

```bash
git clone https://github.com/horiciole/joignable.git
```

```bash
cd joignable
```

```bash
./scripts/install-dev.sh
```

**Sans `sudo`** : le script demande le mot de passe lui-même quand il en a besoin. Lancé avec `sudo`, il refuse de continuer, car les fichiers de compilation et le cache NuGet appartiendraient à root.

Le script :

1. vérifie qu’on est sur Ubuntu ;
2. installe les paquets de base (`git`, `curl`, `openssl`…) ;
3. **installe le SDK .NET 10 (C#) s’il n’est pas déjà là** : depuis le dépôt Ubuntu (24.04), sinon le PPA `dotnet/backports` (22.04), sinon le dépôt de paquets Microsoft ;
4. installe Docker Engine et le greffon Compose depuis le dépôt officiel de Docker, et ajoute votre compte au groupe `docker` ;
5. relève les limites de surveillance de fichiers (inotify) nécessaires à `dotnet watch` (`/etc/sysctl.d/60-joignable-inotify.conf`) ;
6. restaure les outils du dépôt (`dotnet-ef`, PowerShell pour Playwright) et les paquets NuGet ;
7. démarre PostgreSQL (`compose.dev.yaml`) sur le port 5432, ou sur le premier port libre de 5433 à 5450 si 5432 est déjà pris (un PostgreSQL installé sur la machine, par exemple). Le port est gardé dans `.env.dev` et la chaîne de connexion de l’application est réglée en conséquence avec `dotnet user-secrets` (hors du dépôt) ;
8. compile et lance les tests unitaires.

Options :

| Option | Effet |
| --- | --- |
| `--e2e` | installe aussi Chromium et ses dépendances système pour les tests Playwright |
| `--no-db` | ne démarre pas PostgreSQL |

> Si le script vient de vous ajouter au groupe `docker`, reconnectez-vous (ou lancez `newgrp docker`) avant d’utiliser Docker sans `sudo`.

### 1.2 Installation manuelle

Si vous n’êtes pas sur Ubuntu, installez à la main :

- le **SDK .NET 10** : <https://dotnet.microsoft.com/download/dotnet/10.0> ;
- **Docker** avec le greffon Compose : <https://docs.docker.com/engine/install/> ;
- puis, à la racine du dépôt :

```bash
dotnet tool restore
```

```bash
docker compose -f compose.dev.yaml up -d --wait
```

Si le port 5432 est déjà pris, choisissez-en un autre et indiquez-le à l’application :

```bash
echo "JOIGNABLE_DB_PORT=5433" > .env.dev
```

```bash
docker compose --env-file .env.dev -f compose.dev.yaml up -d --wait
```

```bash
dotnet user-secrets set "ConnectionStrings:Joignable" "Host=localhost;Port=5433;Database=joignable;Username=joignable_migrator;Password=dev-migrator" --project src/Joignable.Web
```

### 1.3 Sans Docker

Docker ne sert en développement qu’à fournir PostgreSQL et un serveur SMTP de capture. On peut utiliser ceux de la machine :

```bash
sudo apt install postgresql
```

```bash
scripts/dev-sans-docker.sh
```

Au premier lancement, le script crée la base `joignable` et ses rôles avec les mots de passe de développement (il peut demander le mot de passe `sudo`), puis lance l’application avec `dotnet watch`, inscription ouverte. Il ne supprime jamais rien. Il détecte un serveur SMTP de capture déjà présent sur `localhost:1025` (MailHog ou Mailpit) : les e-mails s’affichent alors sur <http://localhost:8025> ; sinon, ils ne partent pas.

| Option ou variable | Effet |
| --- | --- |
| `--setup` | prépare seulement la base |
| `--invitation` | garde l’inscription sur invitation, comme pendant le pilote |
| `JOIGNABLE_DB_HOST`, `JOIGNABLE_DB_PORT` | PostgreSQL ailleurs que sur `localhost:5432` |
| `JOIGNABLE_SMTP_PORT` | serveur SMTP de capture ailleurs que sur le port 1025 |

Les tests d’intégration (`dotnet test`) et `scripts/e2e.sh` ont toujours besoin de Docker : ils créent une base jetable et un Mailpit, dont le test de bout en bout lit l’API. Si MailHog occupe déjà les ports 1025 et 8025, arrêtez-le avant, ou déplacez le Mailpit de `compose.dev.yaml` (`JOIGNABLE_SMTP_PORT`, `JOIGNABLE_MAILPIT_PORT` dans `.env.dev`).

### 1.4 Lancer l’application

```bash
dotnet watch --project src/Joignable.Web
```

L’application écoute sur <http://localhost:5080>. En développement, les migrations EF Core sont appliquées au démarrage (`Database:MigrateOnStartup`).

Pages utiles :

- <http://localhost:5080/> : accueil ;
- <http://localhost:5080/dev/composants> : vitrine des composants de la charte (développement uniquement) ;
- <http://localhost:5080/dev/whatsapp> : simulateur WhatsApp (développement uniquement) : ouvre une vérification de test et envoie au webhook un message signé, comme Meta ;
- <http://localhost:5080/sante> : vérification de santé (base de données comprise) ;
- <http://localhost:8025> : Mailpit, la boîte de réception qui capture tous les e-mails envoyés en développement.

**Simuler un message WhatsApp** sans téléphone ni compte Meta, application lancée :

```bash
scripts/simulate-whatsapp.sh +237670000001 "Joignable : mon code est ABCD-EFGH"
```

Le script (qui demande `jq`) signe le message avec le secret de développement ; `JOIGNABLE_WHATSAPP_SECRET` et `JOIGNABLE_URL` permettent de viser une autre instance.

Les journaux sortent en JSON sur la console (Serilog). Aucune coordonnée ne doit y apparaître : les propriétés nommées comme un numéro ou un e-mail sont masquées.

### 1.5 Tests

```bash
dotnet test
```

| Projet | Contenu | Prérequis |
| --- | --- | --- |
| `tests/Joignable.Domain.Tests` | règles d’accès, quotas, chiffrement, empreintes, numéros | aucun |
| `tests/Joignable.Web.IntegrationTests` | application complète sur un vrai PostgreSQL jetable | Docker (Testcontainers) |
| `tests/Joignable.E2E` | parcours navigateur à 360 × 640 et 1280 × 800, contrôles axe-core | application lancée, Chromium |

Les tests de parcours sont ignorés tant que `JOIGNABLE_E2E_BASE_URL` n’est pas définie. Pour les lancer, application démarrée dans un autre terminal :

```bash
JOIGNABLE_E2E_BASE_URL=http://localhost:5080 dotnet test tests/Joignable.E2E
```

Si Chromium est déjà installé ailleurs, indiquez son chemin dans `JOIGNABLE_E2E_CHROMIUM`. Si l’inscription est fermée (pilote), fournissez des codes d’invitation dans `JOIGNABLE_E2E_INVITE_CODES` (séparés par des virgules). Les parcours qui passent par WhatsApp utilisent `WhatsAppSimulator` (requête signée) : l’application doit tourner en `Development`, ou `JOIGNABLE_E2E_WHATSAPP_SECRET` doit contenir son secret.

### Test de bout en bout, tous services simulés

```bash
scripts/e2e.sh
```

Le script démarre PostgreSQL et Mailpit, lance l’application en `Development` (inscription et demandeurs ouverts, repli SMS actif), puis les tests Playwright. Le parcours `EndToEndTests` fait jouer quatre personnes à 360 × 640 : une titulaire s’inscrit et vérifie son e-mail, deux proches acceptent (l’un par WhatsApp, l’autre par SMS), un demandeur fait vérifier son identité puis obtient les contacts, la titulaire signale un abus et la modération le sanctionne. Rien ne sort de la machine :

| Service | Simulation en développement |
| --- | --- |
| WhatsApp | requêtes signées au webhook (`WhatsAppSimulator`, `/dev/whatsapp`, `scripts/simulate-whatsapp.sh`) |
| SMS de repli | fournisseur `Simulated` : les SMS sont lisibles sur <http://localhost:5080/dev/sms> |
| E-mails | Mailpit : <http://localhost:8025> |
| Second facteur (TOTP) | code courant des super administrateurs sur <http://localhost:5080/dev/otp> |
| Super administrateur | numéro fictif `+237 650 000 001`, désigné dans `appsettings.Development.json` |

Avec `JOIGNABLE_E2E_SCREENSHOTS=<dossier>`, une capture de chaque écran clé est enregistrée.

### 1.6 Base de données

Rôles créés par `deploy/postgres/init/01-roles.sh` à la création du volume :

| Rôle | Usage | Droits |
| --- | --- | --- |
| `postgres` | administration | super-utilisateur |
| `joignable_migrator` | migrations | propriétaire du schéma |
| `joignable_app` | application en production | lecture et écriture des données, aucun droit sur le schéma ; les migrations des journaux d’audit lui retirent `UPDATE` et `DELETE` |

En développement, l’application se connecte avec `joignable_migrator` pour pouvoir appliquer les migrations au démarrage.

Ajouter une migration :

```bash
dotnet ef migrations add NomDeLaMigration -p src/Joignable.Infrastructure -s src/Joignable.Infrastructure -o Persistence/Migrations
```

Les migrations doivent rester rétrocompatibles (ajouter d’abord, retirer plus tard) pour permettre un retour arrière.

Les commandes Compose de développement passent `--env-file .env.dev`, pour garder le port choisi à l’installation. Repartir d’une base vide :

```bash
docker compose --env-file .env.dev -f compose.dev.yaml down -v
```

```bash
docker compose --env-file .env.dev -f compose.dev.yaml up -d --wait
```

Pour `dotnet ef database update`, exportez le même port : `export JOIGNABLE_DB_PORT=5433` (5432 par défaut).

### 1.7 Faire tourner la pile de production en local

Pour tester Caddy, les images et les secrets comme en production, suivez la section 2 avec `--domain localhost --no-firewall` : Caddy sert alors `https://localhost` avec un certificat local.

---

## 2. Serveur de production

### 2.1 Prérequis

- Un serveur **Ubuntu 22.04 ou 24.04** (2 Go de mémoire suffisent pour le pilote), avec un accès SSH par clé.
- Un **nom de domaine** dont l’enregistrement DNS A (et AAAA si IPv6) pointe vers le serveur, par exemple `joignable.net`.
- Les ports **80 et 443** ouverts vers le serveur (Let’s Encrypt et le trafic HTTPS).
- Une adresse e-mail de contact pour Let’s Encrypt.

### 2.2 Installation automatique

Sur le serveur :

```bash
sudo git clone https://github.com/horiciole/joignable.git /opt/joignable
```

```bash
cd /opt/joignable
```

```bash
sudo ./scripts/install-prod.sh --domain joignable.net --email exploitation@exemple.org --harden-ssh
```

Le script :

1. vérifie Ubuntu et installe les paquets de base ;
2. **installe le SDK .NET 10 (C#) s’il manque** (utile pour les outils et les interventions ; l’application elle-même tourne dans son image Docker) ;
3. installe Docker Engine et Compose ;
4. active les mises à jour de sécurité automatiques (`unattended-upgrades`) et installe `age` pour chiffrer les sauvegardes ;
5. configure le pare-feu `ufw` : seuls SSH, 80/tcp, 443/tcp et 443/udp (HTTP/3) sont ouverts ;
6. avec `--harden-ssh`, interdit la connexion SSH par mot de passe, seulement si une clé est déjà autorisée ;
7. crée `.env` à partir de `.env.example` (domaine et e-mail renseignés) ;
8. **génère les secrets** dans `deploy/secrets/` s’ils n’existent pas : mots de passe PostgreSQL, chaînes de connexion, clés de chiffrement, clé d’empreinte, poivre ;
9. construit les images, lance les migrations puis l’application (`docker compose up -d --wait`) ;
10. programme la sauvegarde nocturne si `BACKUP_AGE_RECIPIENT` est renseigné dans `.env`.

Options :

| Option | Effet |
| --- | --- |
| `--domain <nom>` | domaine servi par Caddy (obligatoire au premier lancement) |
| `--email <adresse>` | contact Let’s Encrypt (obligatoire au premier lancement) |
| `--no-firewall` | ne touche pas au pare-feu (pare-feu de l’hébergeur, conteneur…) |
| `--harden-ssh` | SSH par clé uniquement |
| `--no-start` | prépare tout sans construire ni démarrer |

> **Sauvegardez immédiatement `deploy/secrets/` hors du serveur** (gestionnaire de mots de passe, coffre). Sans les clés de chiffrement, les numéros et e-mails en base sont définitivement illisibles.

Vérification :

```bash
curl https://joignable.net/sante
```

La réponse attendue est `Healthy`.

### 2.3 Ce qui tourne

```text
Internet ──► Caddy (80, 443, HTTP/3) ──► app (8080) ──► db (PostgreSQL)
             réseau « edge »                  réseau « internal », sans accès Internet
```

| Service | Image | Rôle |
| --- | --- | --- |
| `caddy` | `caddy:2.10-alpine` | HTTPS automatique, compression, redirection HTTP → HTTPS, page de maintenance si l’application ne répond pas |
| `app` | construite depuis `Dockerfile` (cible `app`) | application, image minimale sans shell, utilisateur non administrateur, système de fichiers en lecture seule |
| `migrate` | construite depuis `Dockerfile` (cible `migrator`) | applique les migrations avec le rôle `joignable_migrator`, puis s’arrête ; l’application ne démarre qu’après son succès |
| `db` | `postgres:17-alpine` | base de données, volume `db-data`, aucun port publié |

L’application lit ses secrets dans `/run/secrets` (un fichier par clé, `__` séparant les niveaux, par exemple `Crypto__Pepper`) et ne fait confiance à l’en-tête `X-Forwarded-For` que s’il vient du réseau de Caddy.

### 2.4 Configuration

**`.env`** (pas de secret dedans) :

| Variable | Rôle |
| --- | --- |
| `JOIGNABLE_DOMAIN` | domaine servi |
| `ACME_EMAIL` | contact Let’s Encrypt |
| `REGISTRATION_OPEN` | `false` pendant le pilote : inscription sur invitation |
| `SMS_FALLBACK_ENABLED` | active le repli SMS |
| `SMS_PROVIDER`, `SMS_SENDER`, `SMS_ACCOUNT_ID`, `SMS_BASE_URL`, `SMS_MESSAGING_SERVICE_SID`, `SMS_MONTHLY_CAP` | fournisseur SMS (`None`, `Twilio`, `Vonage`, `Infobip`) et ses réglages ; secret dans `deploy/secrets/sms_secret`. Procédure : [whatsapp-et-sms.md](integrations/whatsapp-et-sms.md) |
| `REQUESTER_SIGNUP_OPEN` | ouvre l’inscription des demandeurs |
| `READ_ONLY_MODE` | fige l’application en cas d’incident |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_SECURITY` | serveur d’envoi LWS ; `SMTP_HOST` vide : aucun e-mail n’est envoyé |
| `SMTP_USERNAME`, `SMTP_FROM_ADDRESS`, `SMTP_FROM_NAME` | boîte d’envoi et expéditeur affiché |
| `SMTP_MAX_PER_HOUR` | quota horaire de la boîte : au-delà, les e-mails attendent l’heure suivante |
| `SUPER_ADMIN_PHONE_HASH`, `SUPER_ADMIN_BACKUP_PHONE_HASH` | empreintes des numéros du super administrateur et de son secours (`admin empreinte`, ci-dessous) |
| `ADMIN_ALLOWED_NETWORK` | facultatif : seul réseau (CIDR) d’où `/admin` répond |
| `WHATSAPP_PHONE_NUMBER_ID` | identifiant Meta du numéro de l’application ; les messages adressés à un autre numéro sont ignorés |
| `WHATSAPP_BUSINESS_NUMBER` | numéro de l’application en E.164, pour le lien `wa.me` |
| `BACKUP_AGE_RECIPIENT` | clé publique `age` des sauvegardes |
| `BACKUP_DIR` | dossier local des sauvegardes |

**`deploy/secrets/`** : voir [`deploy/secrets/README.md`](../deploy/secrets/README.md).

Après un changement de `.env` :

```bash
sudo docker compose up -d
```

### 2.5 Mettre à jour

```bash
cd /opt/joignable
```

```bash
sudo git pull
```

```bash
sudo docker compose build
```

```bash
sudo docker compose up -d --wait
```

Les migrations passent automatiquement avant le redémarrage de l’application. Pendant les quelques secondes de bascule, Caddy sert la page de maintenance (`deploy/maintenance/index.html`).

Quand l’intégration continue publiera les images sur le registre GitHub, on pourra remplacer la construction locale par un téléchargement : renseigner `JOIGNABLE_IMAGE` et `JOIGNABLE_MIGRATOR_IMAGE` dans `.env`, puis `docker compose pull` au lieu de `docker compose build`.

### 2.6 Sauvegardes

1. Sur **votre poste** (pas sur le serveur), créez une paire de clés `age` et gardez la clé privée en lieu sûr :

```bash
age-keygen -o joignable-backup.key
```

2. Copiez la clé publique (`age1…`) dans `BACKUP_AGE_RECIPIENT` du `.env` du serveur, puis relancez `install-prod.sh` (ou créez la tâche cron à la main) : `scripts/backup.sh` tourne alors chaque nuit.

`scripts/backup.sh` fait un `pg_dump` chiffré avec `age` **avant** d’écrire sur le disque, garde 7 sauvegardes quotidiennes et 4 hebdomadaires dans `BACKUP_DIR`. La copie hors du serveur, chez un autre prestataire, sera ajoutée quand celui-ci sera choisi (voir la fin du script). Les secrets de `deploy/secrets/` se sauvegardent à part.

Restauration (test mensuel recommandé, sur une machine de recette) :

```bash
age -d -i joignable-backup.key joignable-AAAAMMJJTHHMMSSZ.dump.age > joignable.dump
```

```bash
sudo docker compose exec -T db pg_restore -U postgres -d joignable --clean --if-exists < joignable.dump
```

### 2.7 Exploitation courante

| Besoin | Commande |
| --- | --- |
| État des services | `sudo docker compose ps` |
| Journaux de l’application | `sudo docker compose logs -f app` |
| Journaux de Caddy | `sudo docker compose logs -f caddy` |
| Redémarrer l’application | `sudo docker compose restart app` |
| Console PostgreSQL | `sudo docker compose exec db psql -U postgres -d joignable` |
| Mode lecture seule | `READ_ONLY_MODE=true` dans `.env`, puis `sudo docker compose up -d` |
| Codes d’invitation du pilote | `sudo docker compose run --rm app invitations creer --nombre 20 --jours 30` |
| Empreinte du numéro du super administrateur | `sudo docker compose run --rm app admin empreinte <numéro>` |
| E-mail d’essai (configuration SMTP) | `sudo docker compose run --rm app email tester <adresse>` |

Supervision : faites surveiller `https://<domaine>/sante` par un service externe avec alerte par e-mail.

### 2.8 Rotation des clés de chiffrement

1. Ajoutez un fichier `deploy/secrets/crypto_key_2` (`openssl rand -base64 32`).
2. Dans `compose.yaml`, déclarez le secret et montez-le sur `Crypto__EncryptionKeys__k2` pour le service `app`.
3. Écrivez `k2` dans `deploy/secrets/crypto_current_key_id`, puis `sudo docker compose up -d`.

Les valeurs chiffrées avec `k1` restent lisibles ; les nouvelles utilisent `k2`. Ne supprimez `k1` qu’après la réécriture des anciennes lignes (tâche prévue au jalon M5). Changer `crypto_lookup_key` impose de recalculer toutes les empreintes : opération exceptionnelle.

---

## 3. Dépannage

| Symptôme | Piste |
| --- | --- |
| `dotnet watch` : `The configured user limit (128) on the number of inotify instances has been reached` | relancez `./scripts/install-dev.sh`, qui relève la limite durablement ; ou tout de suite : `sudo sysctl fs.inotify.max_user_instances=1024` |
| Au premier démarrage, erreur `Failed executing DbCommand … __EFMigrationsHistory` | normal sur une base vide : EF Core cherche la table d’historique avant de la créer ; les migrations s’appliquent ensuite |
| `Lancez ce script sans sudo` | `install-dev.sh` se lance sous votre compte : `./scripts/install-dev.sh` |
| `apt-get update signale des erreurs sur des dépôts tiers` | un dépôt sans lien avec Joignable est en erreur ; le script continue. Pour le corriger, voir ci-dessous |
| `a modifié sa valeur « Label »` (PPA par exemple) | accepter le changement une fois : `sudo apt-get update --allow-releaseinfo-change`, ou supprimer le dépôt devenu inutile dans `/etc/apt/sources.list.d/` |
| `NO_PUBKEY …` sur un dépôt tiers | réimporter la clé de ce dépôt selon sa documentation, ou le désactiver dans `/etc/apt/sources.list.d/` |
| `permission denied` sur Docker | reconnectez-vous après l’ajout au groupe `docker`, ou utilisez `sudo` |
| `/sante` répond `Unhealthy` | `docker compose ps db` ; en dev, `docker compose --env-file .env.dev -f compose.dev.yaml up -d --wait`, et vérifiez que `dotnet user-secrets list --project src/Joignable.Web` indique le même port que `.env.dev` |
| `Crypto:… n’est pas configurée` au démarrage | secrets absents de `deploy/secrets/` (production) ou `appsettings.Development.json` modifié (dev) |
| Le service `migrate` échoue | `sudo docker compose logs migrate` ; vérifiez `migrator_connection_string` et le mot de passe de `joignable_migrator` |
| Caddy n’obtient pas de certificat | DNS du domaine, ports 80 et 443 ouverts, `sudo docker compose logs caddy` |
| `address already in use` sur le port de la base | relancez `./scripts/install-dev.sh` : il choisit un port libre et règle l’application ; ou imposez-en un avec `JOIGNABLE_DB_PORT=5440 ./scripts/install-dev.sh` |
| `NU1301` pendant `docker compose build` | le serveur n’accède pas à `api.nuget.org` : proxy ou pare-feu sortant |
