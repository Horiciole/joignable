#!/usr/bin/env bash
# Installation d’un serveur de production (ou de recette) Joignable sur Ubuntu.
# À lancer en root (ou avec sudo) depuis le dépôt cloné sur le serveur, par exemple /opt/joignable.
#
#   sudo ./scripts/install-prod.sh --domain joignable.net --email admin@exemple.org
#
# Options :
#   --domain <nom>      domaine servi par Caddy (obligatoire au premier lancement)
#   --email <adresse>   contact Let’s Encrypt (obligatoire au premier lancement)
#   --no-firewall       ne pas configurer ufw (pare-feu géré ailleurs)
#   --harden-ssh        interdire la connexion SSH par mot de passe (clé obligatoire)
#   --no-start          préparer sans démarrer les conteneurs
#
# Ce que fait le script (idempotent) :
#   1. SDK .NET 10 (C#) s’il manque, Docker Engine et Compose ;
#   2. mises à jour de sécurité automatiques, pare-feu (22, 80, 443) ;
#   3. secrets dans deploy/secrets/ s’ils n’existent pas, fichier .env ;
#   4. construction des images, migrations, démarrage ; sauvegarde nocturne si configurée.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# shellcheck source=scripts/lib.sh
. "$ROOT/scripts/lib.sh"

DOMAIN=""
EMAIL=""
FIREWALL=1
HARDEN_SSH=0
START=1
while [ $# -gt 0 ]; do
  case "$1" in
    --domain) DOMAIN="${2:?--domain attend une valeur}"; shift ;;
    --email) EMAIL="${2:?--email attend une valeur}"; shift ;;
    --no-firewall) FIREWALL=0 ;;
    --harden-ssh) HARDEN_SSH=1 ;;
    --no-start) START=0 ;;
    -h|--help) sed -n '2,22p' "$0"; exit 0 ;;
    *) fail "Option inconnue : $1" ;;
  esac
  shift
done

[ "$(id -u)" -eq 0 ] || fail "Lancer ce script en root : sudo $0 $*"
cd "$ROOT"

require_ubuntu
install_base_packages
install_dotnet
install_docker

info "Outils d’exploitation"
apt_install unattended-upgrades age cron
dpkg-reconfigure -f noninteractive unattended-upgrades >/dev/null 2>&1 || true
ok "Mises à jour de sécurité automatiques activées, age (chiffrement des sauvegardes) installé"

if [ "$FIREWALL" -eq 1 ]; then
  info "Pare-feu : seuls SSH, HTTP et HTTPS sont ouverts"
  apt_install ufw
  ufw allow OpenSSH >/dev/null
  ufw allow 80/tcp >/dev/null
  ufw allow 443/tcp >/dev/null
  ufw allow 443/udp >/dev/null # HTTP/3
  if ufw --force enable >/dev/null 2>&1; then ok "ufw actif"; else warn "ufw n’a pas pu être activé (conteneur ?)."; fi
  warn "Docker publie ses ports en contournant ufw : seul Caddy publie des ports dans compose.yaml."
fi

if [ "$HARDEN_SSH" -eq 1 ]; then
  info "SSH par clé uniquement"
  owner="${SUDO_USER:-root}"
  home="$(getent passwd "$owner" | cut -d: -f6)"
  if [ -s "$home/.ssh/authorized_keys" ]; then
    printf 'PasswordAuthentication no\nKbdInteractiveAuthentication no\nPermitRootLogin prohibit-password\n' \
      > /etc/ssh/sshd_config.d/50-joignable.conf
    systemctl reload ssh 2>/dev/null || systemctl reload sshd 2>/dev/null || true
    ok "Connexion par mot de passe désactivée"
  else
    warn "Aucune clé dans $home/.ssh/authorized_keys : SSH laissé tel quel pour ne pas vous enfermer dehors."
  fi
fi

info "Fichier .env"
if [ ! -f .env ]; then
  cp .env.example .env
  chmod 600 .env
fi
[ -n "$DOMAIN" ] && sed -i "s|^JOIGNABLE_DOMAIN=.*|JOIGNABLE_DOMAIN=${DOMAIN}|" .env
[ -n "$EMAIL" ] && sed -i "s|^ACME_EMAIL=.*|ACME_EMAIL=${EMAIL}|" .env
grep -q '^JOIGNABLE_DOMAIN=.\+' .env || fail "Domaine absent : relancer avec --domain <nom>."
grep -q '^ACME_EMAIL=.\+' .env || fail "E-mail de contact Let’s Encrypt absent : relancer avec --email <adresse>."
ok ".env prêt ($(grep '^JOIGNABLE_DOMAIN=' .env))"

info "Secrets (deploy/secrets/)"
SECRETS="deploy/secrets"
install -d -m 700 "$SECRETS"
new_secret() { # $1 : fichier, $2 : contenu
  if [ ! -s "$SECRETS/$1" ]; then
    printf '%s' "$2" > "$SECRETS/$1"
    echo "   créé : $1"
  fi
  chmod 644 "$SECRETS/$1" # lisible par les conteneurs ; le dossier reste en 700
}
password() { openssl rand -base64 32 | tr -d '/+=' | cut -c1-32; }

new_secret db_admin_password "$(password)"
new_secret db_migrator_password "$(password)"
new_secret db_app_password "$(password)"
new_secret migrator_connection_string \
  "Host=db;Database=joignable;Username=joignable_migrator;Password=$(cat "$SECRETS/db_migrator_password")"
new_secret app_connection_string \
  "Host=db;Database=joignable;Username=joignable_app;Password=$(cat "$SECRETS/db_app_password")"
new_secret db_maintenance_password "$(password)"
new_secret maintenance_connection_string \
  "Host=db;Database=joignable;Username=joignable_maintenance;Password=$(cat "$SECRETS/db_maintenance_password")"
new_secret crypto_current_key_id "k1"
new_secret crypto_key_1 "$(openssl rand -base64 32)"
new_secret crypto_lookup_key "$(openssl rand -base64 32)"
new_secret crypto_pepper "$(openssl rand -base64 32)"
new_secret whatsapp_verify_token "$(password)"
# Fourni par LWS (JOI-005) : fichier vide tant que la boîte n’est pas créée.
[ -e "$SECRETS/smtp_password" ] || { : > "$SECRETS/smtp_password"; echo "   créé (vide) : smtp_password"; }
chmod 644 "$SECRETS/smtp_password"
# Fourni par Meta (JOI-003) : fichier vide tant qu’il n’est pas renseigné, le webhook refuse alors tout.
[ -e "$SECRETS/whatsapp_app_secret" ] || { : > "$SECRETS/whatsapp_app_secret"; echo "   créé (vide) : whatsapp_app_secret"; }
chmod 644 "$SECRETS/whatsapp_app_secret"
# Fourni par le fournisseur SMS (JOI-006) : fichier vide tant que SMS_PROVIDER=None.
[ -e "$SECRETS/sms_secret" ] || { : > "$SECRETS/sms_secret"; echo "   créé (vide) : sms_secret"; }
chmod 644 "$SECRETS/sms_secret"
[ -s "$SECRETS/whatsapp_app_secret" ] || warn "deploy/secrets/whatsapp_app_secret est vide : y mettre le secret de l’application Meta."
ok "Secrets en place"
warn "Copiez deploy/secrets/ dans un coffre hors du serveur : sans ces clés, les données chiffrées sont perdues."

if [ "$START" -eq 1 ]; then
  info "Construction des images"
  docker compose build
  info "Migrations et démarrage"
  docker compose up -d --wait
  ok "Joignable tourne : https://$(grep '^JOIGNABLE_DOMAIN=' .env | cut -d= -f2)/sante"
fi

info "Sauvegarde nocturne"
if grep -q '^BACKUP_AGE_RECIPIENT=.\+' .env; then
  cat > /etc/cron.d/joignable-backup <<CRON
# Sauvegarde chiffrée de Joignable, chaque nuit à 2 h 17 (heure du serveur).
17 2 * * * root cd $ROOT && ./scripts/backup.sh >> /var/log/joignable-backup.log 2>&1
CRON
  ok "Tâche cron installée (/etc/cron.d/joignable-backup)"
else
  warn "BACKUP_AGE_RECIPIENT vide dans .env : aucune sauvegarde programmée (voir docs/installation.md)."
fi

ok "Installation terminée"
