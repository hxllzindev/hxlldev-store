#!/usr/bin/env bash
set -euo pipefail

: "${HXLL_API_KEY:?Set HXLL_API_KEY before running}"
orders_url="${ORDERS_URL:-http://127.0.0.1:5106}"
payments_url="${PAYMENTS_URL:-http://127.0.0.1:8002}"
cookie_jar="$(mktemp)"
trap 'rm -f "$cookie_jar"' EXIT

status="$(curl -sS -o /dev/null -w '%{http_code}' -X POST "${orders_url}/orders" -H 'Content-Type: application/json' --data '{"customerId":"demo-customer","items":[{"productId":"abc","quantity":1}]}')"
test "$status" = "401"

curl -sS -c "$cookie_jar" "${orders_url}/" -o /dev/null
status="$(curl -sS -b "$cookie_jar" -o /dev/null -w '%{http_code}' -X POST "${orders_url}/orders" -H "Origin: ${orders_url}" -H 'Sec-Fetch-Site: same-origin' -H 'Content-Type: application/json' --data '{"customerId":"demo-customer","items":[{"productId":"abc","quantity":1}]}')"
test "$status" = "201"

status="$(curl -sS -b "$cookie_jar" -o /dev/null -w '%{http_code}' -X POST "${orders_url}/orders" -H 'Origin: https://attacker.invalid' -H 'Sec-Fetch-Site: cross-site' -H 'Content-Type: application/json' --data '{"customerId":"demo-customer","items":[{"productId":"abc","quantity":1}]}')"
test "$status" = "401"

status="$(curl -sS -o /dev/null -w '%{http_code}' -X POST "${orders_url}/orders" -H 'Content-Type: application/json' -H "X-API-Key: ${HXLL_API_KEY}" --data '{"customerId":"demo-customer","items":[{"productId":"abc","quantity":-5}]}')"
test "$status" = "400"

status="$(curl -sS -o /dev/null -w '%{http_code}' "${payments_url}/payments/11111111-1111-1111-1111-111111111111")"
test "$status" = "401"

echo "security smoke checks passed"
