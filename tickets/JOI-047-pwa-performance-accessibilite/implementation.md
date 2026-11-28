# Implémentation

## Ce qui a été fait

- `wwwroot/sw.js` : service worker de la coque statique (styles, script, police, icônes) et page **`/hors-ligne.html`** ; les pages ne sont jamais mises en cache (réseau d’abord, page d’explication hors connexion). Enregistré par `site.js`.
- Icônes PNG du manifeste tirées du logo : 192, 512 et 512 « maskable ».
- `scripts/check-budgets.sh`, étape de la CI : CSS 4,1 Ko et JavaScript 1,3 Ko compressés (limite 20 Ko chacun), première page 25 Ko (limite 100 Ko).
- `tests/Joignable.E2E/ResponsiveTests.cs` : 320 (zoom 200 %), 360, 390, 768 et 1280 px sur les pages publiques, sans débordement ni erreur axe-core ; service worker et page hors connexion.

### Mesure Lighthouse 12 (profil mobile lent par défaut, application en local, 28/11/2026)

| Page | Performance | Accessibilité | Bonnes pratiques | LCP | CLS | Poids |
| --- | --- | --- | --- | --- | --- | --- |
| `/` | 100 | 100 | 100 | 1,4 s | 0,004 | 66 Ko |
| `/connexion` | 100 | 100 | 100 | 1,4 s | 0,01 | 66 Ko |
| `/inscription` | 100 | 100 | 100 | 1,5 s | 0,022 | 67 Ko |
| `/c` | 100 | 100 | 100 | 1,5 s | 0 | 66 Ko |
| `/cgu` | 100 | 100 | 100 | 1,5 s | 0 | 67 Ko |

## Comment c’est vérifié

- Mesures ci-dessus ; budgets vérifiés en CI ; `ResponsiveTests` (6 tests) et axe-core sur chaque écran du parcours complet (`EndToEndTests`).
