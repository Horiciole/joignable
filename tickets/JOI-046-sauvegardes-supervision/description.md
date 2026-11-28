# JOI-046 · Sauvegardes hors serveur, restauration testée et supervision

| | |
| --- | --- |
| Statut | En cours |
| Jalon | M5 — Administration et durcissement |
| Dépend de | [JOI-004](../JOI-004-hebergement-domaine/) |
| Références | Spécifications techniques §11 (exploitation) |

## Contexte

`scripts/backup.sh` chiffre et garde les sauvegardes sur le serveur ; la copie hors serveur et la supervision restent à brancher.

## Objectif

Ne pas perdre plus de 24 heures de données, et être prévenu d’une panne.

## Périmètre

- Copie des sauvegardes chiffrées chez un autre prestataire (rclone ou équivalent).
- Sauvegarde des pièces d’identité selon la même règle.
- Test de restauration mensuel documenté.
- Supervision externe de `/sante` avec alerte par e-mail.
- Procédures écrites : fuite de données, compromission du compte du super administrateur, blocage du compte WhatsApp (bascule SMS), restauration.

## Critères d’acceptation

- [ ] Une restauration complète sur une machine vierge est réalisée et chronométrée.
