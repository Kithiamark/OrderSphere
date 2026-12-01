# OrderSphere

An enterprise-grade Order Management REST API built with **.NET 9**, **Clean Architecture**, **Domain-Driven Design (DDD)**, and **CQRS**.

OrderSphere focuses on production engineering fundamentals: strict domain encapsulation, decoupled read/write pipelines, JWT authentication with role-based and ownership authorization, pooled SQL reads, zero-downtime online SQLite backups, traceable structured JSON logging, multi-stage Docker containerization, and GitHub Actions CI/CD.

---

## Architecture

Dependencies strictly point inward — the core domain has zero references to databases, HTTP, or external frameworks.

```mermaid
graph TD
    API["OrderSphere.Api (Minimal APIs, JWT Auth, Middleware, Health)"] --> APP["OrderSphere.Application (CQRS, MediatR, Validation, Logging)"]
    INFRA["OrderSphere.Infrastructure (EF Core, SQLite, Connection Pool, Online Backup)"] --> APP
    APP --> DOMAIN["OrderSphere.Domain (Aggregates, Value Objects, Result Pattern)"]
    INFRA --> DOMAIN
```

| Project | Responsibility |
| :--- | :--- |
| **`src/OrderSphere.Domain`** | Pure C# business rules: `Order` aggregate root, `Money` & `Sku` value objects, strongly-typed IDs (`OrderId`, `CustomerId`), domain events, and the `Result` pattern. |
| **`src/OrderSphere.Application`** | CQRS commands & queries via MediatR, `FluentValidation` pipeline behavior, structured latency logging behavior, and abstractions (`IUnitOfWork`, `ISqlConnectionFactory`, `ICurrentUser`, `IDatabaseBackupService`). |
| **`src/OrderSphere.Infrastructure`** | EF Core `ApplicationDbContext` (SQLite), repositories, pooled ADO.NET connection factory, and atomic online SQLite backup/restore service. |
| **`src/OrderSphere.Api`** | .NET 9 Minimal API endpoints, HS256 JWT Bearer authentication, RBAC (`RequireAdmin`) & ownership protection, `CorrelationIdMiddleware`, RFC 7807 Problem Details, and SQLite database health checks. |

---

## Key Capabilities

- **Domain Integrity & Result Pattern:** Business invariants (e.g., cannot cancel shipped or already-cancelled orders, currency safety) return typed `Result` errors mapped to RFC 7807 Problem Details (`400`, `403`, `404`, `409`) instead of throwing control-flow exceptions.
- **CQRS Read/Write Split:** State mutations go through EF Core aggregates and `IUnitOfWork`; high-throughput read summaries (`/summary`) check out pooled ADO.NET connections and execute parameterized SQL (`@OrderId`) with `DbDataReader`.
- **Authentication & Authorization:** PBKDF2-SHA256 salted password verification, HS256 JWT Bearer tokens, `ICurrentUser` ownership checks (preventing IDOR attacks between customers), and `RequireAdmin` role policies.
- **Zero-Downtime Online Backups:** Uses SQLite's transactional `BackupDatabase` API (avoiding WAL file-copy corruption) with automated point-in-time restore testing.
- **Structured Observability:** UTC JSON console logs (`AddJsonConsole`) with `X-Correlation-ID` propagation across middleware, MediatR handlers, and EF Core SQL commands.
- **Container & CI/CD Ready:** Multi-stage `Dockerfile` (SDK build stage + lightweight ASP.NET runtime stage), `docker-compose.yml` with host volume mounts, `/health` DB connectivity probe, and GitHub Actions CI/CD workflow.

---

## API Endpoints

| Method | Route | Access | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/health` | Public | Verifies app liveness and live SQLite database connectivity |
| `POST` | `/api/v1/auth/login` | Public | Authenticates credentials and returns a signed JWT Bearer token |
| `GET` | `/api/v1/auth/me` | Authenticated | Returns decoded JWT identity claims |
| `POST` | `/api/v1/orders` | Customer / Admin | Creates a draft order (`201 Created`) |
| `GET` | `/api/v1/orders/{id}` | Owner / Admin | Retrieves an order and its items via EF Core |
| `GET` | `/api/v1/orders/{id}/summary` | Owner / Admin | Retrieves aggregated order summary via pooled raw SQL |
| `POST` | `/api/v1/orders/{id}/cancel` | Owner / Admin | Cancels an eligible order (`200 OK` / `409 Conflict`) |
| `POST` | `/api/v1/admin/backups` | Admin only | Triggers an atomic online SQLite backup snapshot |

### Seeded Development Accounts
| Email | Password | Role |
| :--- | :--- | :--- |
| `alice@ordersphere.dev` | `AlicePass123!` | `Customer` |
| `bob@ordersphere.dev` | `BobPass123!` | `Customer` |
| `admin@ordersphere.dev` | `AdminPass123!` | `Admin` |

---

## Quick Start

### Run Locally (.NET 9 SDK)
```bash
dotnet run --project src/OrderSphere.Api
```
The API starts on `http://localhost:5189` and automatically applies EF Core migrations on startup.

### Run with Docker Compose
```bash
docker compose up --build -d
```
The containerized API listens on `http://localhost:8080`, persisting SQLite data to `./data` and online backups to `./backups`.

### Run the Automated Test Suite
```bash
dotnet test OrderSphere.sln
```
Includes **40 automated tests** (24 unit tests + 16 full HTTP integration tests covering order lifecycle, validation, pooled SQL queries, JWT auth, IDOR/RBAC enforcement, correlation IDs, health checks, and online backup/restore drills).

### Interactive End-to-End Demo Script
With the API running, walk through every endpoint live:
```bash
./scripts/demo.sh http://localhost:5189 --pause
```
Or inspect structured logs and SQLite rows directly:
```bash
./scripts/query_logs.py --sql
./scripts/inspect_db.py src/OrderSphere.Api/ordersphere.db
```
