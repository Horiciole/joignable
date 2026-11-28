#!/usr/bin/env bash
# Budgets de poids (JOI-047), vérifiés en CI : CSS et JavaScript ≤ 20 Ko compressés chacun,
# première page (HTML + CSS + JS + police + icône) ≤ 100 Ko compressés.
set -euo pipefail
cd "$(dirname "$0")/.."
root=src/Joignable.Web/wwwroot
fail=0

gz() { gzip -9c "$1" | wc -c; }
check() { # $1 libellé, $2 octets, $3 limite
  printf '%-28s %6d octets (limite %d)\n' "$1" "$2" "$3"
  if [ "$2" -gt "$3" ]; then echo "::error::Budget dépassé : $1"; fail=1; fi
}

css=$(gz "$root/css/site.css")
js=$(gz "$root/js/site.js")
font=$(stat -c%s "$root/fonts/figtree-latin.woff2")
icon=$(gz "$root/img/icon.svg")
html=0
if [ -n "${JOIGNABLE_URL:-}" ]; then
  html=$(curl -fsS "$JOIGNABLE_URL/" | gzip -9c | wc -c)
fi

check "CSS (gzip)" "$css" 20480
check "JavaScript (gzip)" "$js" 20480
check "Première page (gzip)" $((html + css + js + font + icon)) 102400
exit $fail
