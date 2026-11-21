#!/usr/bin/env bash
# Fonctions communes aux scripts d’installation (Ubuntu 22.04 et 24.04).
# Ce fichier est chargé par install-dev.sh et install-prod.sh ; il ne s’exécute pas seul.

DOTNET_CHANNEL="10.0"

# Aucun arrêt silencieux : toute commande en échec affiche où et quoi.
set -o errtrace
trap 'printf "\033[1;31m ✗\033[0m Échec à la ligne %s : %s\n" "$LINENO" "$BASH_COMMAND" >&2' ERR

info()  { printf '\033[1;36m==>\033[0m %s\n' "$*"; }
ok()    { printf '\033[1;32m ✓\033[0m %s\n' "$*"; }
warn()  { printf '\033[1;33m !\033[0m %s\n' "$*" >&2; }
fail()  { printf '\033[1;31m ✗\033[0m %s\n' "$*" >&2; exit 1; }

# Exécute une commande en administrateur (sudo si besoin).
as_root() {
  if [ "$(id -u)" -eq 0 ]; then "$@"; else sudo "$@"; fi
}

# Pour un poste de développement : refuser « sudo », qui rendrait bin/, obj/ et ~/.nuget propriété de root.
# (root sans sudo reste accepté : conteneurs, CI.)
refuse_sudo() {
  if [ "$(id -u)" -eq 0 ] && [ -n "${SUDO_USER:-}" ]; then
    fail "Lancez ce script sans sudo : ./scripts/install-dev.sh (le mot de passe sera demandé quand il faut)."
  fi
}

require_ubuntu() {
  [ -r /etc/os-release ] || fail "Système non reconnu (/etc/os-release absent)."
  # shellcheck disable=SC1091
  . /etc/os-release
  [ "${ID:-}" = "ubuntu" ] || fail "Ce script cible Ubuntu (détecté : ${ID:-inconnu})."
  case "${VERSION_ID:-}" in
    22.04|24.04) ok "Ubuntu ${VERSION_ID}" ;;
    *) warn "Ubuntu ${VERSION_ID:-?} n’est pas testé (22.04 et 24.04 le sont). On continue." ;;
  esac
  UBUNTU_VERSION="${VERSION_ID:-}"
  UBUNTU_CODENAME="${VERSION_CODENAME:-${UBUNTU_CODENAME:-}}"
}

# Met à jour les index apt sans s’arrêter si un dépôt tiers de la machine est en erreur
# (clé GPG manquante, dépôt modifié, PPA abandonné…) : ces dépôts ne servent pas à Joignable.
# Si un paquet nécessaire manque vraiment, l’installation qui suit échouera avec un message clair.
apt_update() {
  if ! as_root apt-get update -qq; then
    warn "« apt-get update » signale des erreurs sur des dépôts tiers (voir ci-dessus)."
    warn "On continue avec les index disponibles. Pour corriger ces dépôts, voir docs/installation.md §3."
  fi
}

apt_install() {
  as_root env DEBIAN_FRONTEND=noninteractive apt-get install -y -qq --no-install-recommends "$@"
}

install_base_packages() {
  info "Paquets de base"
  apt_update
  apt_install ca-certificates curl gnupg git openssl software-properties-common
  ok "Paquets de base installés"
}

has_dotnet_sdk() {
  command -v dotnet >/dev/null 2>&1 && dotnet --list-sdks 2>/dev/null | grep -q "^${DOTNET_CHANNEL%%.*}\."
}

# Installe le SDK .NET 10 (C#) s’il manque :
#  1. dépôt Ubuntu (24.04 et suivantes le fournissent) ;
#  2. sinon PPA dotnet/backports (22.04) ;
#  3. sinon dépôt de paquets Microsoft.
install_dotnet() {
  info "SDK .NET ${DOTNET_CHANNEL} (C#)"
  if has_dotnet_sdk; then
    ok "Déjà installé : $(dotnet --version)"
    return
  fi

  local pkg="dotnet-sdk-${DOTNET_CHANNEL}"
  apt_update
  if ! apt-cache policy "$pkg" 2>/dev/null | grep -q 'Candidate: [0-9]'; then
    if [ "${UBUNTU_VERSION}" = "22.04" ]; then
      info "Ajout du PPA dotnet/backports"
      as_root add-apt-repository -y ppa:dotnet/backports
    else
      info "Ajout du dépôt de paquets Microsoft"
      local deb
      deb="$(mktemp --suffix=.deb)"
      curl -fsSL "https://packages.microsoft.com/config/ubuntu/${UBUNTU_VERSION}/packages-microsoft-prod.deb" -o "$deb"
      as_root dpkg -i "$deb"
      rm -f "$deb"
    fi
    apt_update
  fi

  apt_install "$pkg"
  has_dotnet_sdk || fail "Le SDK .NET ${DOTNET_CHANNEL} n’a pas pu être installé."
  ok "SDK .NET installé : $(dotnet --version)"
}

# Docker Engine et le greffon Compose, depuis le dépôt officiel de Docker.
install_docker() {
  info "Docker Engine et Docker Compose"
  if command -v docker >/dev/null 2>&1 && docker compose version >/dev/null 2>&1; then
    ok "Déjà installés : $(docker --version | cut -d, -f1), compose $(docker compose version --short)"
  else
    as_root install -m 0755 -d /etc/apt/keyrings
    curl -fsSL https://download.docker.com/linux/ubuntu/gpg | as_root gpg --dearmor --yes -o /etc/apt/keyrings/docker.gpg
    as_root chmod a+r /etc/apt/keyrings/docker.gpg
    echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.gpg] https://download.docker.com/linux/ubuntu ${UBUNTU_CODENAME} stable" \
      | as_root tee /etc/apt/sources.list.d/docker.list >/dev/null
    apt_update
    apt_install docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
    ok "Docker installé"
  fi

  if command -v systemctl >/dev/null 2>&1 && [ -d /run/systemd/system ]; then
    as_root systemctl enable --now docker >/dev/null 2>&1 || warn "Impossible d’activer le service docker via systemd."
  fi
}

# Docker sans sudo pour l’utilisateur courant (prend effet à la prochaine session).
add_user_to_docker_group() {
  local user="${SUDO_USER:-$(id -un)}"
  if [ "$user" != "root" ] && ! id -nG "$user" | grep -qw docker; then
    as_root usermod -aG docker "$user"
    warn "« $user » ajouté au groupe docker : reconnectez-vous (ou lancez « newgrp docker »)."
  fi
}

# Docker CLI à utiliser : sans sudo si possible.
docker_cmd() {
  if docker info >/dev/null 2>&1; then docker "$@"; else as_root docker "$@"; fi
}
