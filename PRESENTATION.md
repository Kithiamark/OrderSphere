# OrderSphere — Complete Live Presentation & Demo Guide

> **Goal:** Walk anyone (professor, tech lead, interviewer, or team) through **every single concept in [`docs/`](docs/README.md)** — proving what is **built & live right now** with real SQL, Kibana-style JSON log queries, live orders, connection pooling timings, real SQLite backups, JWT security, and 40 automated tests, while clearly distinguishing what is **designed on the roadmap**.

---

## 0. Two-Minute Setup Before You Present

Open **two terminals** side by side:

### Terminal 1 (Left — Live Server + Capture Structured JSON Logs)
```bash
export PATH=$HOME/.dotnet:$HOME/.dotnet/tools:$PATH
Backup__Directory=./backups dotnet run --project src/OrderSphere.Api | tee /tmp/ordersphere.log
```
Wait for `Now listening on: http://localhost:5189`.
- **Why `Backup__Directory=./backups`?** So when you trigger an online backup in the demo, the `.db` snapshot lands right in `./backups/` at the project root where everyone can see it immediately!
- **Why `| tee /tmp/ordersphere.log`?** It prints live JSON logs on screen **and** saves them to `/tmp/ordersphere.log` so you can filter them like Kibana in Terminal 2!

### Terminal 2 (Right — Demo Commands, Log Queries & DB Inspector)
Keep Terminal 2 ready for either:
- **Fast automated walkthrough (interactive):** `./scripts/demo.sh http://localhost:5189 --pause`
- **OR manual endpoint-by-endpoint testing** (commands below) — you can also run requests visually in **Bruno** or VS Code REST Client via [OrderSphere.Api.http](src/OrderSphere.Api/OrderSphere.Api.http).

---

## 1. Master Map: Every Concept in `docs/` & How to Show It

| Doc | Concept | Status | How You Demonstrate It Live |
| :--- | :--- | :---: | :--- |
| [docs/01](docs/01-clean-architecture-and-ddd.md) | Clean Architecture & DDD | ✅ **Live** | Show 4 projects in `src/`; open [Order.cs](src/OrderSphere.Domain/Orders/Order.cs) & [Money.cs](src/OrderSphere.Domain/Shared/Money.cs); trigger `409 Conflict` double-cancel; run 24 instant unit tests. |
| [docs/02](docs/02-cqrs-and-mediatr.md) | CQRS, MediatR & Pipelines | ✅ **Live** | Show `Commands/` vs `Queries/`; send bad currency `"INVALID"` -> `400` from [ValidationBehavior.cs](src/OrderSphere.Application/Common/Behaviors/ValidationBehavior.cs); show `ElapsedMs` from [LoggingBehavior.cs](src/OrderSphere.Application/Common/Behaviors/LoggingBehavior.cs). |
| [docs/03](docs/03-docker-and-containerization.md) | Docker & Multi-Stage Builds | ✅ **Live** | Show [Dockerfile](Dockerfile) (Stage 1 SDK vs Stage 2 Runtime) & [docker-compose.yml](docker-compose.yml) (bind mounts `./data` & `./backups`, zero-dep `/health` probe). |
| [docs/04](docs/04-sql-connection-pooling-and-stored-procedures.md) | SQL, Pooling & Raw Queries | ✅ **Live** | Show live EF Core SQL via `./scripts/query_logs.py --sql`; inspect real rows via `./scripts/inspect_db.py`; run 15-request burst against `/summary` to show connection pool warm-up vs reuse; point at `@OrderId` in [GetOrderSummaryQueryHandler.cs](src/OrderSphere.Application/Orders/Queries/GetOrderSummary/GetOrderSummaryQueryHandler.cs). |
| [docs/05](docs/05-database-backup-and-disaster-recovery.md) | Online Backup & Restore | ✅ **Live** | Trigger `POST /api/v1/admin/backups`, show `./backups/ordersphere_backup_*.db` with `ls -lh backups/`, query the snapshot with `./scripts/inspect_db.py`, and run `DatabaseBackupRestoreTests` live! |
| [docs/06](docs/06-structured-logging-and-observability.md) | Structured JSON Logs & Tracing | ✅ **Live** | Copy `X-Correlation-ID` from any HTTP response and run `./scripts/query_logs.py --cid <id>` (Kibana-style trace across Middleware + MediatR + EF Core SQL). |
| [docs/07](docs/07-cicd-pipelines-and-zero-downtime-deployment.md) | CI/CD & Health Probes | ✅ **Live** | Hit `GET /health` (real SQLite check in [DatabaseHealthCheck.cs](src/OrderSphere.Api/Health/DatabaseHealthCheck.cs)); show [.github/workflows/ci-cd.yml](.github/workflows/ci-cd.yml) gating merges on all 40 tests. |
| [docs/10](docs/10-authentication-authorization-and-jwts.md) | JWT Auth, RBAC & IDOR | ✅ **Live** | No token -> `401`; Alice login -> signed HS256 JWT; Bob tries Alice's order -> `403`; Alice tries `/admin/backups` -> `403`; Admin succeeds -> `200`. |
| [docs/08](docs/08-database-indexing-and-query-performance.md) | DB Indexing & B-Trees | 📄 **Designed** | Show B-Tree & Covering Index design in `docs/08` + explain `OrderConfiguration.cs` as next step for millions of rows. |
| [docs/09](docs/09-distributed-caching-and-redis.md) | Distributed Caching (Redis) | 📄 **Designed** | Show Cache-Aside & Invalidation flow in `docs/09`; explain starting with built-in `AddDistributedMemoryCache()` and swapping to Redis/Valkey in Docker. |
| [docs/11](docs/11-the-transactional-outbox-pattern.md) | Transactional Outbox | 📄 **Designed** | Show the domain events already raised on [Order.cs](src/OrderSphere.Domain/Orders/Order.cs) (`OrderCreatedDomainEvent`, `OrderCancelledDomainEvent`) and how `docs/11` persists them atomically. |
| [docs/12](docs/12-mobile-client-resilience-and-idempotency.md) | Mobile Idempotency | 📄 **Designed** | Show the elevator double-charge problem & `Idempotency-Key` filter blueprint in `docs/12`. |

---

## 2. Step-by-Step Manual Endpoint Demo (Actual Orders!)

Use these exact commands in **Terminal 2** when you want to test specific endpoints one by one instead of running the automated script:

### A. Verify Health Check (No Token Needed)
```bash
curl -i http://localhost:5189/health
```
*Explain:* Returns `200 OK` + `Healthy` only if [DatabaseHealthCheck.cs](src/OrderSphere.Api/Health/DatabaseHealthCheck.cs) confirms SQLite is actually reachable.

### B. Prove Endpoints Are Locked (`401 Unauthorized`)
```bash
curl -i -X POST http://localhost:5189/api/v1/orders \
  -H "Content-Type: application/json" \
  -d '{"currency":"USD"}'
```

### C. Login as Alice (`Customer`) & Save Her JWT
```bash
ALICE_TOKEN=$(curl -s -X POST http://localhost:5189/api/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"alice@ordersphere.dev","password":"AlicePass123!"}' \
  | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")

# Verify decoded JWT claims:
curl -s http://localhost:5189/api/v1/auth/me \
  -H "Authorization: Bearer $ALICE_TOKEN" | python3 -m json.tool
```

### D. Create an Actual Order & Capture Its `OrderId` + `X-Correlation-ID`
```bash
curl -i -X POST http://localhost:5189/api/v1/orders \
  -H "Authorization: Bearer $ALICE_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"currency":"USD"}'
```
Copy the returned `orderId` (and note the `X-Correlation-ID` header!):
```bash
ORDER_ID="<paste-orderId-here>"
```

### E. Trigger Validation Pipeline (`400 Bad Request` — Never Hits DB!)
```bash
curl -i -X POST http://localhost:5189/api/v1/orders \
  -H "Authorization: Bearer $ALICE_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"currency":"INVALID"}'
```

### F. Compare the Two CQRS Read Paths (EF Core vs. Pooled Raw SQL)
```bash
# 1. EF Core Aggregate Graph Read (GET /api/v1/orders/{id})
curl -s http://localhost:5189/api/v1/orders/$ORDER_ID \
  -H "Authorization: Bearer $ALICE_TOKEN" | python3 -m json.tool

# 2. High-Performance Pooled Raw SQL Read (GET /api/v1/orders/{id}/summary)
curl -s http://localhost:5189/api/v1/orders/$ORDER_ID/summary \
  -H "Authorization: Bearer $ALICE_TOKEN" | python3 -m json.tool
```

### G. Prove Ownership / IDOR Protection (`403 Forbidden`)
```bash
BOB_TOKEN=$(curl -s -X POST http://localhost:5189/api/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"bob@ordersphere.dev","password":"BobPass123!"}' \
  | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")

# Bob has a valid JWT, but tries to cancel Alice's order -> 403 Forbidden!
curl -i -X POST http://localhost:5189/api/v1/orders/$ORDER_ID/cancel \
  -H "Authorization: Bearer $BOB_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"reason":"Unauthorized hijack"}'
```

### H. Cancel as Alice (`200 OK`) & Trigger Domain Invariant (`409 Conflict`)
```bash
# 1st cancel -> 200 OK
curl -i -X POST http://localhost:5189/api/v1/orders/$ORDER_ID/cancel \
  -H "Authorization: Bearer $ALICE_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"reason":"Wrong size"}'

# 2nd cancel -> 409 Conflict (Order.AlreadyCancelled via Result Pattern!)
curl -i -X POST http://localhost:5189/api/v1/orders/$ORDER_ID/cancel \
  -H "Authorization: Bearer $ALICE_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"reason":"Cancel again"}'
```

---

## 3. How to Show What SQL Is Actually Running

You can prove the real SQL in **three ways**:

### 1. Live EF Core SQL Queries from the Server Log
Because [appsettings.json](src/OrderSphere.Api/appsettings.json) sets `"Microsoft.EntityFrameworkCore.Database.Command": "Information"`, every `INSERT`, `SELECT`, and `UPDATE` EF Core generates is logged live. Filter just the SQL statements:
```bash
./scripts/query_logs.py --sql
```
You will see real parameterized SQL like:
`INSERT INTO "Orders" ("Id", "CancellationReason", "CreatedAtUtc", "Currency", "CustomerId", "Status", "UpdatedAtUtc") VALUES (@p0, @p1, ...)`

### 2. Inspect the Actual SQLite Tables & Rows Live
```bash
./scripts/inspect_db.py src/OrderSphere.Api/ordersphere.db
```
*(Or if you installed `sqlite3`: `sqlite3 src/OrderSphere.Api/ordersphere.db "SELECT Id, Status, Currency, CancellationReason FROM Orders;"`)*

### 3. Show the Parameterized Raw SQL Query in Code
Open [GetOrderSummaryQueryHandler.cs](src/OrderSphere.Application/Orders/Queries/GetOrderSummary/GetOrderSummaryQueryHandler.cs) and point to:
- `LEFT JOIN OrderItems i ON o.Id = i.OrderId` + `COALESCE(SUM(i.UnitPrice * i.Quantity), 0)`
- `WHERE o.Id = @OrderId` via `command.Parameters.Add(param)` (prevents SQL Injection)
- `DbDataReader` streaming straight into `OrderSummaryDto` (zero EF tracking overhead)

---

## 4. How to Show "Kibana-Like" Structured Logs Live

Our API emits **single-line UTC JSON logs** (`AddJsonConsole` with `IncludeScopes = true`), the exact format Elasticsearch/Kibana ingests. Use our terminal Kibana query tool in Terminal 2:

```bash
# 1. Trace ONE exact request end-to-end (paste X-Correlation-ID from step D above!)
./scripts/query_logs.py --cid <paste-X-Correlation-ID-here>

# 2. Show only Warnings & Errors (validation rejections, 403/409 conflicts)
./scripts/query_logs.py --warnings

# 3. Show CQRS request timings (ElapsedMs from LoggingBehavior)
./scripts/query_logs.py --timing
```

**What to say while running `--cid`:**
> *"In production with 5,000 concurrent users, logs are mixed together. Here I filter strictly by `CorrelationId` — just like Kibana — and immediately see the HTTP request, MediatR handler start, the exact SQL statement that ran, and total latency in milliseconds."*

---

## 5. How to Demonstrate Connection Pooling Live

1. **Show the config & code:**
   - [appsettings.json](src/OrderSphere.Api/appsettings.json): `"Database": "Data Source=ordersphere.db;Pooling=true;"`
   - [SqliteConnectionFactory.cs](src/OrderSphere.Infrastructure/Data/SqliteConnectionFactory.cs) registered as a **Singleton** in [DependencyInjection.cs](src/OrderSphere.Infrastructure/DependencyInjection.cs).
   - Point to `await using DbConnection connection = _sqlConnectionFactory.CreateConnection();` in [GetOrderSummaryQueryHandler.cs](src/OrderSphere.Application/Orders/Queries/GetOrderSummary/GetOrderSummaryQueryHandler.cs) — explain that `DisposeAsync` **returns the connection to the pool** instead of closing/recreating it.
   - Point to `SqliteConnection.ClearAllPools();` in [SqliteDatabaseBackupService.cs](src/OrderSphere.Infrastructure/Data/SqliteDatabaseBackupService.cs) — proof that pools stay open in memory and must be cleared before restoring a database file!

2. **Run a 15-request live burst to show warm-up vs. pooled reuse speed:**
```bash
for i in $(seq 1 15); do
  curl -s -o /dev/null -w "Request #%02d -> HTTP %{http_code} in %{time_total}s\n" \
    http://localhost:5189/api/v1/orders/$ORDER_ID/summary \
    -H "Authorization: Bearer $ALICE_TOKEN"
done

# Then check server-side handler latency (ElapsedMs):
./scripts/query_logs.py --timing | tail -n 30
```
*Notice how request #1 initializes/warms the pool (~15–30ms), and requests #2–15 reuse the warm pooled connection in **1–3ms**!*

---

## 6. Where Database Backups Are Done, Stored & Proven Live

### Exact File Locations
| Mode | Live SQLite Database | Online Backup Snapshots |
| :--- | :--- | :--- |
| **Local (`dotnet run` with `Backup__Directory=./backups`)** | `src/OrderSphere.Api/ordersphere.db` | `./backups/ordersphere_backup_YYYYMMDD_HHMMSS.db` |
| **Local (`dotnet run` default)** | `src/OrderSphere.Api/ordersphere.db` | `src/OrderSphere.Api/bin/Debug/net9.0/backups/...` |
| **Docker (`docker compose up`)** | `./data/ordersphere.db` *(mounted to `/app/data`)* | `./backups/ordersphere_backup_YYYYMMDD_HHMMSS.db` *(mounted to `/app/backups`)* |

### Live Backup & Verification Demo
```bash
# 1. Alice (Customer) is blocked by RBAC -> 403 Forbidden
curl -i -X POST http://localhost:5189/api/v1/admin/backups \
  -H "Authorization: Bearer $ALICE_TOKEN"

# 2. Admin logs in and triggers zero-downtime online backup -> 200 OK
ADMIN_TOKEN=$(curl -s -X POST http://localhost:5189/api/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@ordersphere.dev","password":"AdminPass123!"}' \
  | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")

curl -s -X POST http://localhost:5189/api/v1/admin/backups \
  -H "Authorization: Bearer $ADMIN_TOKEN" | python3 -m json.tool

# 3. Show the actual backup file on disk!
ls -lh backups/

# 4. Prove the backup snapshot is a real, readable, uncorrupted SQLite DB containing your live orders!
LATEST_BACKUP=$(ls -t backups/ordersphere_backup_*.db | head -n 1)
./scripts/inspect_db.py "$LATEST_BACKUP"
```

### Live Disaster Recovery (Restore) Proof
Run the automated point-in-time restore drill test right in front of your audience:
```bash
export PATH=$HOME/.dotnet:$HOME/.dotnet/tools:$PATH
export DOTNET_SYSTEM_NET_DISABLEIPV6=1
dotnet test tests/OrderSphere.IntegrationTests --filter DatabaseBackupRestoreTests --verbosity normal
```
*Explain what just happened:* The test created Order 1 -> took an atomic snapshot -> created Order 2 -> ran `RestoreBackupAsync()` -> verified Order 1 survived and Order 2 rolled back cleanly!

---

## 7. Closing With Full Test Proof & Roadmap Honesty

Run the entire suite (40/40 tests):
```bash
dotnet test OrderSphere.sln
```

**Closing statement:**
> *"Everything I just demoed — Clean Architecture, DDD invariants, CQRS writes & pooled SQL reads, JWT auth with IDOR/RBAC protection, traceable JSON logs, atomic online SQLite backups, real DB health checks, Docker packaging, and CI/CD — is working and covered by 40 passing unit and integration tests. The next 4 scaling layers — composite B-Tree indexes (`docs/08`), distributed caching via `IDistributedCache`/Redis (`docs/09`), the transactional outbox (`docs/11`), and mobile `Idempotency-Key` protection (`docs/12`) — are already architected in my `docs/` folder ready for phase 2."*

---

## 8. Quick Q&A Cheat Sheet ("If They Ask X, Say Y")

| If they ask... | Your 2-sentence answer |
| :--- | :--- |
| **"Why 4 projects instead of 1?"** | *"To enforce Clean Architecture's dependency rule. My business rules in `Domain` have zero references to SQLite or ASP.NET, so I can swap databases or test business logic in milliseconds without a database."* |
| **"Why use the Result pattern instead of `try/catch` exceptions?"** | *"Exceptions are for crashes like a dead disk, not normal rules like 'order already cancelled.' Returning a `Result` avoids stack-trace overhead and makes failure cases explicit in the method signature."* |
| **"Why use both EF Core and raw SQL?"** | *"That's CQRS. EF Core is great for writes because it tracks aggregates and invariants, while raw parameterized SQL with `DbDataReader` skips tracking overhead on high-volume read queries."* |
| **"What is connection pooling?"** | *"Opening a new DB connection every request is slow because of handshakes and auth. Connection pooling keeps warm connections in memory — `await using` returns the connection to the pool instead of destroying it."* |
| **"Why can't you just copy the `.db` file for backups?"** | *"Running databases use Write-Ahead Logging (WAL), so a raw file copy mid-write can capture half a transaction and corrupt the file. SQLite's `BackupDatabase` API copies pages transactionally with zero downtime."* |
| **"Why is your Dockerfile split into two stages?"** | *"Stage 1 uses the large .NET SDK (~850 MB) to compile, and Stage 2 copies only the compiled DLLs into the small ASP.NET runtime image (~220 MB) — smaller, faster, and no compiler/source code in production."* |
| **"How do you stop SQL injection in your raw SQL query?"** | *"I never concatenate user input into SQL strings. I pass `@OrderId` as a `DbParameter`, so the database treats it strictly as data, never executable SQL."* |
| **"Why did Bob get `403` instead of `401`?"** | *"`401 Unauthorized` means 'I don't know who you are' (missing/invalid token). `403 Forbidden` means 'I know you are Bob, and you are not allowed to touch Alice's order or run Admin backups.'"* |
| **"What is `X-Correlation-ID` for?"** | *"When thousands of requests hit an API at once, logs interleave. `CorrelationIdMiddleware` stamps one unique ID onto the response header and the `ILogger` scope, so every log line for that request can be filtered together in Kibana."* |
| **"Why SQLite instead of Postgres/SQL Server?"** | *"SQLite lets anyone clone and run the whole solution and 40 tests locally with zero setup. Because of Clean Architecture and EF Core + `ISqlConnectionFactory`, swapping to PostgreSQL only touches the `Infrastructure` project."* |
