# Implémentation

## Ce qui a été fait

- `scripts/backup.sh` : sauvegarde aussi le volume des pièces d’identité (archive chiffrée avec `age`), et copie les fichiers chiffrés hors du serveur avec `rclone` (`BACKUP_RCLONE_REMOTE`), avec un avertissement s’il n’est pas configuré.
- `scripts/restore.sh` : restauration complète (base, puis pièces) sur une machine préparée par `install-prod.sh`, chronométrée, vérification de `/sante`.
- `docs/exploitation/procedures.md` : supervision externe de `/sante` et du ping de sauvegarde, alertes de l’application, test de restauration mensuel avec registre, procédures écrites (fuite de données, compromission du super administrateur, blocage WhatsApp et bascule SMS, panne).

## Comment c’est vérifié

- `shellcheck` sans remarque. La restauration réelle sur une machine vierge reste à faire et à chronométrer (critère).
