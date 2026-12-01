#!/usr/bin/env bash
set -euo pipefail

# Usage:
#   ./scripts/demo.sh                         # Runs against dotnet run (http://localhost:5189)
#   ./scripts/demo.sh http://localhost:8080   # Runs against Docker container
#   ./scripts/demo.sh http://localhost:5189 --pause   # Pauses after each step for live presenting

BASE_URL="http://localhost:5189"
PAUSE=false

for arg in "$@"; do
  if [[ "$arg" == "--pause" ]]; then
    PAUSE=true
  elif [[ "$arg" == http* ]]; then
    BASE_URL="$arg"
  fi
done

pause_if_needed() {
  if [[ "$PAUSE" == "true" ]]; then
    echo ""
    read -rp "👉 Press [Enter] for next step..."
  fi
}

json_get() {
  python3 -c "import sys, json; print(json.load(sys.stdin)['$1'])"
}

step() {
  echo ""
  echo "================================================================="
  echo "  $1"
  echo "================================================================="
}

echo "🚀 OrderSphere Live Demo targeting: $BASE_URL"

# 1. Health Check
step "1. ZERO-DOWNTIME HEALTH CHECK (GET /health — verifies app + SQLite DB)"
curl -sS -w "\nHTTP Status: %{http_code}\n" "$BASE_URL/health"
pause_if_needed

# 2. Unauthenticated request blocked
step "2. SECURITY GATE (POST /api/v1/orders without JWT -> expects 401)"
curl -sS -o /dev/null -w "HTTP Status: %{http_code} (Blocked before hitting business logic)\n" \
  -X POST "$BASE_URL/api/v1/orders" \
  -H "Content-Type: application/json" \
  -d '{"currency":"USD"}'
pause_if_needed

# 3. Login as Alice
step "3. JWT AUTHENTICATION (POST /api/v1/auth/login as Alice)"
ALICE_LOGIN=$(curl -sS -X POST "$BASE_URL/api/v1/auth/login" \
  -H "Content-Type: application/json" \
  -d '{"email":"alice@ordersphere.dev","password":"AlicePass123!"}')
echo "$ALICE_LOGIN" | python3 -m json.tool
ALICE_TOKEN=$(echo "$ALICE_LOGIN" | json_get accessToken)
pause_if_needed

# 4. Create Order + Show X-Correlation-ID
step "4. CREATE ORDER + CORRELATION ID (POST /api/v1/orders -> expects 201)"
CREATE_HEADERS=$(mktemp)
CREATE_BODY=$(curl -sS -D "$CREATE_HEADERS" -X POST "$BASE_URL/api/v1/orders" \
  -H "Authorization: Bearer $ALICE_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"currency":"USD"}')
grep -iE "^(HTTP/|X-Correlation-ID:)" "$CREATE_HEADERS"
rm -f "$CREATE_HEADERS"
echo "$CREATE_BODY" | python3 -m json.tool
ORDER_ID=$(echo "$CREATE_BODY" | json_get orderId)
echo "👉 Look at the server terminal logs for that exact CorrelationId!"
pause_if_needed

# 5. Validation Pipeline
step "5. PIPELINE VALIDATION (Bad currency 'INVALID' -> expects 400 Problem Details)"
curl -sS -w "\nHTTP Status: %{http_code}\n" \
  -X POST "$BASE_URL/api/v1/orders" \
  -H "Authorization: Bearer $ALICE_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"currency":"INVALID"}' | sed '$!{s/^/  /}'
pause_if_needed

# 6. CQRS Fast Raw SQL Read Path
step "6. CQRS POOLED RAW SQL READ (GET /api/v1/orders/$ORDER_ID/summary -> expects 200)"
curl -sS -X GET "$BASE_URL/api/v1/orders/$ORDER_ID/summary" \
  -H "Authorization: Bearer $ALICE_TOKEN" | python3 -m json.tool
pause_if_needed

# 7. IDOR / Ownership Protection (Bob tries to hijack Alice's order)
step "7. OWNERSHIP / IDOR PROTECTION (Bob tries to cancel Alice's order -> expects 403)"
BOB_TOKEN=$(curl -sS -X POST "$BASE_URL/api/v1/auth/login" \
  -H "Content-Type: application/json" \
  -d '{"email":"bob@ordersphere.dev","password":"BobPass123!"}' | json_get accessToken)

curl -sS -w "\nHTTP Status: %{http_code}\n" \
  -X POST "$BASE_URL/api/v1/orders/$ORDER_ID/cancel" \
  -H "Authorization: Bearer $BOB_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"reason":"Bob trying to cancel Alice order"}'
pause_if_needed

# 8. Domain Rules + Result Pattern (Cancel once -> 200, cancel twice -> 409)
step "8. DOMAIN RULES & RESULT PATTERN (Alice cancels -> 200, cancels again -> 409 Conflict)"
echo "First cancel attempt:"
curl -sS -o /dev/null -w "  HTTP Status: %{http_code} (Order transitioned Draft -> Cancelled)\n" \
  -X POST "$BASE_URL/api/v1/orders/$ORDER_ID/cancel" \
  -H "Authorization: Bearer $ALICE_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"reason":"Ordered wrong size"}'

echo "Second cancel attempt (violates domain invariant):"
curl -sS -w "\nHTTP Status: %{http_code}\n" \
  -X POST "$BASE_URL/api/v1/orders/$ORDER_ID/cancel" \
  -H "Authorization: Bearer $ALICE_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"reason":"Cancel again"}'
pause_if_needed

# 9. Role-Based Access Control (Admin Online Backup)
step "9. ROLE-BASED ACCESS + ZERO-DOWNTIME ONLINE BACKUP (POST /api/v1/admin/backups)"
echo "Alice (Customer role) tries to run backup:"
curl -sS -o /dev/null -w "  HTTP Status: %{http_code} (Blocked by RequireAdmin policy!)\n" \
  -X POST "$BASE_URL/api/v1/admin/backups" \
  -H "Authorization: Bearer $ALICE_TOKEN"

echo "Admin logs in and triggers online backup:"
ADMIN_TOKEN=$(curl -sS -X POST "$BASE_URL/api/v1/auth/login" \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@ordersphere.dev","password":"AdminPass123!"}' | json_get accessToken)

curl -sS -X POST "$BASE_URL/api/v1/admin/backups" \
  -H "Authorization: Bearer $ADMIN_TOKEN" | python3 -m json.tool

echo ""
echo "✅ DEMO COMPLETE!"
