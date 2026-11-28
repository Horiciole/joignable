# Secrets de production

Ce dossier contient les secrets lus par Docker Compose (`compose.yaml`). **Rien d’autre que ce fichier n’est versionné.**

Le script `scripts/install-prod.sh` les génère s’ils n’existent pas. Pour les créer à la main :

| Fichier | Contenu |
| --- | --- |
| `db_admin_password` | Mot de passe du super-utilisateur PostgreSQL `postgres` |
| `db_migrator_password` | Mot de passe du rôle `joignable_migrator` (migrations) |
| `db_app_password` | Mot de passe du rôle `joignable_app` (application) |
| `migrator_connection_string` | `Host=db;Database=joignable;Username=joignable_migrator;Password=…` |
| `app_connection_string` | `Host=db;Database=joignable;Username=joignable_app;Password=…` |
| `db_maintenance_password` | Mot de passe du rôle `joignable_maintenance` (purge des journaux de plus de 12 mois, rien d’autre) |
| `maintenance_connection_string` | `Host=db;Database=joignable;Username=joignable_maintenance;Password=…` |
| `crypto_current_key_id` | Identifiant de la clé de chiffrement courante, par exemple `k1` |
| `crypto_key_1` | Clé AES-256 : `openssl rand -base64 32` |
| `crypto_lookup_key` | Clé HMAC des empreintes : `openssl rand -base64 32` |
| `crypto_pepper` | Poivre des codes et jetons : `openssl rand -base64 32` |
| `smtp_password` | Mot de passe de la boîte d’envoi LWS (`SMTP_USERNAME` dans `.env`). Vide tant que `SMTP_HOST` est vide. |
| `whatsapp_app_secret` | Secret de l’application Meta (tableau de bord Meta, « Paramètres de l’application ») : clé de la signature `X-Hub-Signature-256`. Vide, le webhook refuse tout. |
| `sms_secret` | Secret du fournisseur SMS choisi par `SMS_PROVIDER` : Auth Token (Twilio), API secret (Vonage) ou clé d’API (Infobip). Vide tant que `SMS_PROVIDER=None`. Voir [docs/integrations/whatsapp-et-sms.md](../../docs/integrations/whatsapp-et-sms.md). |
| `whatsapp_verify_token` | Jeton choisi pour l’inscription du webhook chez Meta (`hub.verify_token`) : `openssl rand -base64 24` |

Règles :

- dossier en `700`, fichiers en `644` (lisibles par les conteneurs, pas par les autres comptes du serveur) ;
- **sauvegarder ces fichiers hors du serveur** (gestionnaire de secrets) : sans les clés de chiffrement, les numéros en base sont illisibles ;
- changer `crypto_lookup_key` impose de recalculer toutes les empreintes (opération exceptionnelle, voir spécifications §8).
