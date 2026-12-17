# Architecture Decision Records (ADR) — PaymentEngine

This document captures the key architectural and technical decisions made during the design and implementation of **PaymentEngine**, along with their context, rationale, and trade-offs.

---

## ADR-001: Clean Architecture & Domain-Driven Design (DDD)

- **Status:** Accepted
- **Date:** 2026-12

### Context
Payment systems contain strict business invariants (e.g., preventing negative balances, enforcing valid state transitions) that must remain isolated from frameworks, databases, and messaging infrastructure. Tightly coupling business rules with ASP.NET Core controllers or EF Core makes testing, evolution, and maintenance difficult.

### Decision
Structure the solution using **Clean Architecture** layers (`Domain`, `Application`, `Infrastructure`, `API`) and apply **DDD** principles so that core business rules and invariants live inside the domain model with zero external dependencies.

### Consequences
- **Positive:** High testability of domain logic; clear separation of concerns; infrastructure components (SQL Server, Redis, RabbitMQ) can be swapped or upgraded with minimal impact on business logic.
- **Negative / Trade-off:** More initial boilerplate, mappings, and project references compared to a simple layered or transaction-script API.

### Alternatives Considered
- **Simple N-Tier / Transaction Script:** Rejected because business logic tends to leak into services and controllers as payment workflows grow.

---

## ADR-002: Idempotency with Valid GUID `Idempotency-Key` & Redis

- **Status:** Accepted
- **Date:** 2026-12

### Context
Network timeouts, client retries, and concurrent requests can trigger duplicate `POST /api/payments` calls. In a payment system, processing the same logical request more than once leads to duplicate debits and financial inconsistency.

### Decision
Require a valid **GUID** in the `Idempotency-Key` HTTP header on payment creation endpoints and coordinate request execution and response caching through **Redis**.
- Verified under concurrent load using **Grafana k6** (10 simultaneous requests sharing the same GUID key debited the source account only once: `990 -> 985`).

### Consequences
- **Positive:** Prevents duplicate debits under retries and race conditions; fast lookup for repeated requests; strict input format (`GUID`) avoids arbitrary or malformed cache keys.
- **Negative / Trade-off:** Introduces an additional runtime dependency on Redis; clients must generate and persist a valid GUID per logical payment attempt.

### Alternatives Considered
- **Database-only uniqueness check without caching:** Rejected for hot paths because repeated retries hit SQL Server unnecessarily and complicate returning the original cached response.
- **Arbitrary string keys:** Rejected in favor of strict GUID validation to keep keys uniform, collision-resistant, and safe for storage.

---

## ADR-003: Transactional Outbox Pattern with MassTransit & RabbitMQ

- **Status:** Accepted
- **Date:** 2026-12

### Context
When a payment succeeds, the system needs to persist the state change in SQL Server **and** publish an integration event to RabbitMQ. Publishing directly to the broker inside or immediately after the database transaction introduces the dual-write problem (e.g., DB commit succeeds, but RabbitMQ publish fails).

### Decision
Use the **Transactional Outbox** pattern via **MassTransit** and **RabbitMQ** so that payment state changes and outgoing event records are committed atomically within the same database transaction, and a background relay publishes them asynchronously to the message broker.

### Consequences
- **Positive:** Eliminates silent message loss during broker outages or network blips; guarantees at-least-once event delivery for downstream consumers.
- **Negative / Trade-off:** Introduces slight eventual consistency delay between the HTTP response and event consumption; requires maintaining outbox tables and cleanup policies.

### Alternatives Considered
- **Direct `Publish()` without Outbox:** Rejected due to risk of inconsistency between SQL Server state and RabbitMQ events during partial failures.

---

## ADR-004: Distributed Observability with Serilog, OpenTelemetry & Jaeger

- **Status:** Accepted
- **Date:** 2026-12

### Context
Troubleshooting failed or slow payment requests across HTTP, SQL Server, Redis, and RabbitMQ is difficult with plain unstructured console logs alone.

### Decision
- Propagate `X-Correlation-ID` across every incoming request and outgoing response.
- Emit structured logs with **Serilog**.
- Export distributed traces to **Jaeger** using **OpenTelemetry**.
- Expose `/health/ready` to verify dependency readiness before routing traffic.

### Consequences
- **Positive:** End-to-end visibility into request latency and failure points across services; straightforward correlation of logs and traces during incident investigation and concurrency testing.
- **Negative / Trade-off:** Small runtime and storage overhead for collecting and exporting telemetry; requires running Jaeger in local/staging environments.

### Alternatives Considered
- **Console logging only:** Rejected because tracing asynchronous message flows and concurrent requests becomes nearly impossible without correlation IDs and spans.
