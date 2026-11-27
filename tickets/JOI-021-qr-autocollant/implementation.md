# Implémentation

## Ce qui a été fait

- `/autocollant` (`Pages/Profile/Sticker`) : aperçu et feuille d’impression `@page 80mm 50mm` sans marge, QR de 40 mm avec zone blanche, « EN CAS D’URGENCE », prénom si autorisé, code et nom de domaine ; bouton « Imprimer ».
- `/profil/qr` : QR en SVG téléchargeable (QRCoder, correction d’erreur M, zone blanche de 4 modules), pointant vers `App:PublicBaseUrl/p/{jeton}`.
- `App:PublicBaseUrl` : `https://${JOIGNABLE_DOMAIN}` en production (`compose.yaml`), `http://localhost:5080` en développement.

## Comment c’est vérifié

- Rendu vérifié à l’écran (Playwright, parcours de bout en bout). Le critère « lisible par l’appareil photo d’un téléphone d’entrée de gamme » reste à vérifier sur papier.
