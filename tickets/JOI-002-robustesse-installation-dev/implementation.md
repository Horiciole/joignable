# Implémentation

## Ce qui a été fait

- `scripts/lib.sh` : `apt_update` qui avertit au lieu d’échouer ; piège `ERR` qui affiche la ligne et la commande en échec ; `refuse_sudo`.
- `scripts/install-dev.sh` :
  - `choose_db_port` : port du conteneur déjà démarré, sinon `JOIGNABLE_DB_PORT`, sinon `.env.dev`, sinon le premier port libre ; test par connexion TCP (`/dev/tcp`), sans dépendre de `ss` ;
  - `raise_inotify_limits` : écrit `/etc/sysctl.d/60-joignable-inotify.conf` (1024 instances, 524 288 surveillances au minimum) et l’applique.
- `compose.dev.yaml` : port publié `127.0.0.1:${JOIGNABLE_DB_PORT:-5432}`.
- `DesignTimeDbContextFactory` : lit `JOIGNABLE_DB_PORT` pour `dotnet ef database update`.
- EF Core : avertissement `NoEntityTypeConfigurationsWarning` ignoré tant qu’aucune table métier n’existe.
- `docs/installation.md` : dépannage correspondant.

## Comment c’est vérifié

Chaque cas reproduit dans un conteneur Ubuntu 24.04 : faux dépôt apt sans fichier Release, `SUDO_USER` défini, port 5432 occupé par un autre processus, limite inotify ramenée à 128.
