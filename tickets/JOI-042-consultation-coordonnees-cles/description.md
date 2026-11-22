# JOI-042 · Consultation journalisée des coordonnées et protection des clés

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M5 — Administration et durcissement |
| Dépend de | [JOI-040](../JOI-040-super-administrateur-2fa/) |
| Références | Cahier des charges §10 (accès aux coordonnées en clair)<br>Spécifications techniques §3 (route `/admin/coordonnees/{id}`), §8 (gestion des clés) |

## Contexte

Exception du lancement : le super administrateur peut lire un numéro en clair, dans trois cas seulement.

## Objectif

Déchiffrement encadré pour le super administrateur, et chiffrement des clés de protection des données.

## Périmètre

- Page `/admin/coordonnees/{id}` : motif obligatoire (réquisition, signalement instruit, incident technique), second facteur récent, ligne `AdminAuditLog` écrite avant l’affichage.
- Le reste de la modération ne voit que des coordonnées masquées (`IContactMasker`).
- Aucun export en masse.
- Chiffrement des clés ASP.NET Data Protection au repos (supprime l’avertissement `No XML encryptor configured`).
- Tâche de réécriture des valeurs chiffrées avec une ancienne clé (rotation).

## Hors périmètre

- Déblocage à deux personnes : avant l’ouverture au public (phase 3), hors MVP.

## Critères d’acceptation

- [ ] Une consultation sans motif ou sans second facteur récent est refusée et rien n’est déchiffré.
