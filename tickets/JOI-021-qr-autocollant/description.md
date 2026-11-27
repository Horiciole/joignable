# JOI-021 · QR code SVG et autocollant imprimable (écran 9)

| | |
| --- | --- |
| Statut | En cours |
| Jalon | M3 — Profil et relations |
| Dépend de | [JOI-020](../JOI-020-profil-titulaire/) |
| Références | Cahier des charges §12 (l’autocollant utile seul)<br>Spécifications techniques §9 (images, impression de l’autocollant)<br>Maquette : écran 9 |

## Contexte

L’autocollant QR est utile dès le premier utilisateur, même sans proches inscrits.

## Objectif

Générer le QR côté serveur et proposer un autocollant prêt à imprimer.

## Périmètre

- QR en SVG avec QRCoder, zone blanche autour, pointant vers `https://joignable.net/p/{jeton}`.
- Page `/autocollant` : feuille d’impression `@page` 80 × 50 mm, marges nulles, logo, code, mention courte.
- Téléchargement du QR en SVG.

## Critères d’acceptation

- [ ] Le QR imprimé se lit avec l’appareil photo d’un téléphone d’entrée de gamme.
