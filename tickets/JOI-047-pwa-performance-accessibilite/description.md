# JOI-047 · Application installable, performance et accessibilité mesurées

| | |
| --- | --- |
| Statut | À faire |
| Jalon | M5 — Administration et durcissement |
| Dépend de | [JOI-037](../JOI-037-journal-titulaire/) |
| Références | Spécifications techniques §9 (application installable, objectifs de performance, matrice de test) |

## Contexte

Les pages doivent rester rapides sur un téléphone d’entrée de gamme et une connexion lente.

## Objectif

Atteindre les budgets du §9 et rendre l’application installable.

## Périmètre

- Service worker minimal : coque statique en cache et page « Pas de connexion » ; jamais de page avec des données personnelles en cache.
- Icônes PNG du manifeste tirées du logo.
- Mesure Lighthouse (profil mobile lent) des pages clés : performance ≥ 90, accessibilité ≥ 95, LCP ≤ 2,5 s, CLS ≤ 0,1.
- Budgets : CSS et JavaScript ≤ 20 Ko compressés chacun, première page ≤ 100 Ko.
- Matrice : 360 × 640, 390 × 844, 768 × 1024, 1280 × 800 ; Chrome et Samsung Internet, Safari iOS, Firefox ; zoom 200 % ; lecteur d’écran.

## Critères d’acceptation

- [ ] Rapport de mesure joint à `implementation.md` ; budgets vérifiés en CI.
