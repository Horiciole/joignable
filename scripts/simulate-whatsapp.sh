#!/usr/bin/env bash
# Simule un message WhatsApp entrant (JOI-013) : envoie au webhook un corps au format de Meta,
# signé avec le secret de l’application (HMAC-SHA256, en-tête X-Hub-Signature-256).
#
#   scripts/simulate-whatsapp.sh <numéro E.164> <texte> [url du webhook]
#   scripts/simulate-whatsapp.sh +237670000001 "Joignable : mon code est ABCD-EFGH"
#
# Variables : JOIGNABLE_WHATSAPP_SECRET (défaut : secret de développement d’appsettings.Development.json),
#             JOIGNABLE_URL (défaut : http://localhost:5080).
set -euo pipefail

if [ $# -lt 2 ]; then
  sed -n '2,10p' "$0" | sed 's/^# \{0,1\}//'
  exit 2
fi

from="${1#+}"
text="$2"
url="${3:-${JOIGNABLE_URL:-http://localhost:5080}/webhooks/whatsapp}"
secret="${JOIGNABLE_WHATSAPP_SECRET:-dev-whatsapp-app-secret}"

case "$from" in
  *[!0-9]*|"") echo "Numéro invalide : chiffres uniquement, avec l’indicatif (ex. +237670000001)." >&2; exit 2 ;;
esac

command -v jq >/dev/null || { echo "jq est requis (sudo apt-get install -y jq)." >&2; exit 1; }

id="wamid.sim.$(openssl rand -hex 16)"
body="$(jq -cn --arg from "$from" --arg text "$text" --arg id "$id" --arg ts "$(date +%s)" '{
  object: "whatsapp_business_account",
  entry: [{ id: "0", changes: [{ field: "messages", value: {
    messaging_product: "whatsapp",
    metadata: { display_phone_number: "0", phone_number_id: "0" },
    contacts: [{ profile: { name: "Simulateur" }, wa_id: $from }],
    messages: [{ from: $from, id: $id, timestamp: $ts, type: "text", text: { body: $text } }]
  }}]}]
}')"
signature="sha256=$(printf '%s' "$body" | openssl dgst -sha256 -hmac "$secret" -r | cut -d' ' -f1)"

status="$(curl -sS -o /dev/null -w '%{http_code}' -X POST "$url" \
  -H 'Content-Type: application/json' -H "X-Hub-Signature-256: $signature" --data-binary "$body")"
echo "Message $id envoyé : réponse $status"
[ "$status" = "200" ]
