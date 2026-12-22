#!/usr/bin/env bash
# End-to-end smoke test for the local compose stack.
# Seeds stock, places an order via gateway-api, waits for fulfilled, then replays the Idempotency-Key.
set -euo pipefail

GATEWAY_URL="${GATEWAY_URL:-http://localhost:18081}"
INVENTORY_URL="${INVENTORY_URL:-http://localhost:18083}"
TIMEOUT_SECONDS="${TIMEOUT_SECONDS:-60}"

fail() { echo "Smoke test failed: $1" >&2; exit 1; }
pass() { echo "PASS  $1"; }

sku="SMOKE-$(tr -dc 'A-Z0-9' </dev/urandom | head -c 8)"
idempotency_key="$(uuidgen 2>/dev/null || cat /proc/sys/kernel/random/uuid)"
order_body="{\"customerId\":\"smoke-customer\",\"items\":[{\"sku\":\"$sku\",\"quantity\":2,\"unitPriceCents\":1500}]}"

curl -fsS -X PUT "$INVENTORY_URL/stock/$sku" -H 'Content-Type: application/json' -d '{"available":10}' >/dev/null \
  || fail "stock seeding for $sku"
pass "stock seeded for $sku"

first="$(curl -fsS -X POST "$GATEWAY_URL/orders" -H "Idempotency-Key: $idempotency_key" \
  -H 'Content-Type: application/json' -d "$order_body")" || fail "order submission"
order_id="$(echo "$first" | sed -n 's/.*"id":"\([^"]*\)".*/\1/p')"
[ -n "$order_id" ] || fail "order response has no id"
pass "order accepted with id $order_id"

deadline=$(( $(date +%s) + TIMEOUT_SECONDS ))
status=""
while [ "$(date +%s)" -lt "$deadline" ]; do
  sleep 2
  status="$(curl -fsS "$GATEWAY_URL/orders/$order_id" | sed -n 's/.*"status":"\([^"]*\)".*/\1/p')"
  [ "$status" = "fulfilled" ] && break
done
[ "$status" = "fulfilled" ] || fail "order $order_id reached fulfilled (last status: $status)"
pass "order $order_id reached fulfilled"

replay="$(curl -fsS -X POST "$GATEWAY_URL/orders" -H "Idempotency-Key: $idempotency_key" \
  -H 'Content-Type: application/json' -d "$order_body")" || fail "replay submission"
replay_id="$(echo "$replay" | sed -n 's/.*"id":"\([^"]*\)".*/\1/p')"
[ "$replay_id" = "$order_id" ] || fail "replayed Idempotency-Key returned $replay_id, expected $order_id"
pass "replayed Idempotency-Key returns the same order id"

echo "Smoke test passed."
