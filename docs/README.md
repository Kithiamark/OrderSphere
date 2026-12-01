# OrderSphere Master Enterprise Knowledge Base

Welcome to the **OrderSphere** enterprise engineering curriculum.
To provide the ultimate learning progression, every concept is organized in the **Perfect Understanding Order**: from internal domain models outward to databases, performance scaling, security, distributed reliability, and client delivery.

---

## 🗺️ The Perfect Understanding Curriculum

### Phase 1: Core Architecture & In-Process Logic (The Foundations)
1. **[01. Clean Architecture & Domain-Driven Design (DDD)](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/01-clean-architecture-and-ddd.md)**
   - The Dependency Inversion Principle (DIP) & layer rules.
   - Entities vs Value Objects (`Money`, `Sku`).
   - The Beginner Trap: "Primitive Obsession" vs Strongly-typed IDs (`OrderId`, `CustomerId`).
   - Aggregate Roots & Encapsulation.
   - The Result Pattern (replacing slow business exceptions).

2. **[02. CQRS, MediatR & Pipeline Behaviors](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/02-cqrs-and-mediatr.md)**
   - The "God Service" anti-pattern vs CQRS.
   - Commands (state mutations) vs Queries (read projections).
   - MediatR decoupled dispatch via `ISender`.
   - Pipeline Behaviors: FluentValidation interception (`ValidationBehavior`) and latency tracking (`LoggingBehavior`).

---

### Phase 2: Packaging & Containerization (The Environment)
3. **[03. Docker & Containerization](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/03-docker-and-containerization.md)**
   - Containers vs Virtual Machines.
   - Multi-stage build deep-dive: SDK Heavy Workshop vs ASP.NET Lightweight Runtime Van.
   - Layer caching optimization (`COPY *.csproj` first).
   - `.dockerignore` rules preventing leaks.
   - Multi-container orchestration with `docker-compose.yml`.

---

### Phase 3: Relational Persistence, Performance & Safety (The Database)
4. **[04. SQL, Connection Pooling & Stored Procedures](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/04-sql-connection-pooling-and-stored-procedures.md)**
   - The raw connection penalty (DNS, TCP 3-way handshake, TLS, auth).
   - Connection Pooling mechanics (the rental car fleet).
   - Decision matrix: EF Core vs Dapper vs Raw ADO.NET (`DbCommand`).
   - SQL query design: `LEFT JOIN`, `COALESCE`, and SQL Injection immunity via `@OrderId`.
   - Stored Procedures and forward-only row streaming with `DbDataReader`.

5. **[05. Database Backup & Disaster Recovery](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/05-database-backup-and-disaster-recovery.md)**
   - Why naive file copying (`cp data.db backup.db`) corrupts running databases (Write-Ahead Logging / WAL).
   - The Online Zero-Downtime Backup API.
   - Disaster recovery drill in C#: Clearing the connection pool and restoring pages.
   - Automated point-in-time snapshot tests.

---

### Phase 4: Scaling & Security (The Enterprise Hardening)
6. **[08. Database Indexing, B-Trees & Query Performance](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/08-database-indexing-and-query-performance.md)**
   - Table Scans vs Index Seeks.
   - How Balanced Trees (B-Trees) achieve logarithmic search ($O(\log N)$).
   - Clustered vs Non-Clustered Indexes.
   - The Covering Index pattern (`INCLUDE` columns) to eliminate disk key lookups.
   - How to configure indexes in EF Core.

7. **[09. Distributed Caching & Redis](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/09-distributed-caching-and-redis.md)**
   - In-Memory Cache vs Shared Distributed Cache (Redis).
   - The Cache-Aside pattern in C# using `IDistributedCache`.
   - Cache Invalidation: How to evict stale entries on state mutations.

8. **[10. Authentication, Authorization & JWTs](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/10-authentication-authorization-and-jwts.md)**
   - What is a JSON Web Token? (Header, Payload Claims, Cryptographic Signature).
   - Stateless authentication across container clusters.
   - Securing Minimal APIs with `.RequireAuthorization()` and Role Policies.

---

### Phase 5: Distributed Reliability, Observability & Client Delivery
9. **[11. The Transactional Outbox Pattern & Reliable Messaging](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/11-the-transactional-outbox-pattern.md)**
   - The Dual-Write Problem (saving to SQL vs publishing to RabbitMQ/Kafka/Email).
   - The Transactional Outbox Pattern: Atomic single-transaction event capture.
   - Background polling workers with `Microsoft.Extensions.Hosting.BackgroundService`.
   - Guaranteed at-least-once message delivery.

10. **[06. Structured Logging & Observability (Serilog / Kibana)](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/06-structured-logging-and-observability.md)**
    - Why string interpolation is an anti-pattern for log analytics.
    - Semantic message templates and JSON log schemas.
    - Distributed request tracing with Correlation IDs (`X-Correlation-ID`).
    - Ambient logging scopes with `ILogger.BeginScope`.

11. **[12. Mobile Client Resilience & Idempotency (iOS / Android)](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/12-mobile-client-resilience-and-idempotency.md)**
    - The reality of mobile network drops (subways, elevators, flaky Wi-Fi).
    - The Double-Charge disaster and Idempotent operations.
    - Implementing `Idempotency-Key` filters in .NET 9 Minimal APIs.
    - The 3 Golden Rules for mobile backend delivery.

12. **[07. CI/CD Pipelines & Zero-Downtime Deployment](file:///home/kithia/Documents/antigravity/goofy-bardeen/docs/07-cicd-pipelines-and-zero-downtime-deployment.md)**
    - Continuous Integration with GitHub Actions gating.
    - Automated test reporting (`.trx`).
    - Container tagging with git commit SHAs.
    - Zero-downtime rolling deployments using `/health` probes.
