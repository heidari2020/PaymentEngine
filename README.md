# 💳 PaymentEngine

> A resilient, high-integrity backend payment service built with **.NET**, **Clean Architecture**, and **DDD** — engineered to handle retries, concurrent bursts, and failures without ever double-charging.

---

## ✨ Why This Project?

In distributed payment systems, **duplicate requests**, **network timeouts**, and **partial failures** aren't edge cases — they're Tuesday. `PaymentEngine` demonstrates how to build a production-style payment flow that stays consistent under pressure:

- **🛡️ True Idempotency:** Enforces a valid GUID `Idempotency-Key` header and coordinates concurrent requests with Redis so retrying (even simultaneously) never results in double debits.
- **📦 Transactional Outbox:** Saves payment state changes and domain/integration events atomically, then relays them asynchronously to **RabbitMQ** via **MassTransit**.
- **🔍 End-to-End Observability:** Propagates `X-Correlation-ID` across every request, structures logs with **Serilog**, and exports distributed traces to **Jaeger** via **OpenTelemetry**.
- **❤️ Readiness Health Checks:** Exposes `/health/ready` to monitor critical dependencies (SQL Server, Redis, RabbitMQ) before accepting traffic.

---

## 🧰 Tech Stack

| Layer | Technologies |
| :--- | :--- |
| **Core & API** | .NET, ASP.NET Core, Clean Architecture, DDD |
| **Data & Caching** | SQL Server, Entity Framework Core, Redis |
| **Messaging** | RabbitMQ, MassTransit (Transactional Outbox) |
| **Observability** | Serilog, OpenTelemetry, Jaeger |
| **Testing** | xUnit, FluentAssertions, Grafana k6 |
| **Infrastructure** | Docker & Docker Compose |

---

## 🚀 Quick Start

Clone the repository and spin up the full stack (API, SQL Server, Redis, RabbitMQ, and Jaeger):

```bash
docker compose up -d
```
Once the containers are healthy, explore the services:

- **Payment API:** `http://localhost:5000`
- **Health Check:** `http://localhost:5000/health/ready`
- **RabbitMQ Management:** `http://localhost:15672` (`guest` / `guest`)
- **Jaeger Tracing UI:** `http://localhost:16686`

---

## 🧪 Testing & Verification

### 1. Automated Integration Tests
Run the full xUnit integration test suite (verifying health checks, idempotent retries, and insufficient-balance handling):

```bash
dotnet test
```
### 2. Concurrency & Race Condition Test (`k6`)
Simulate **10 simultaneous requests** sharing a single GUID `Idempotency-Key` to prove that the source account is debited **exactly once**.

**macOS / Linux / Git Bash:**
```bash
docker run --rm -i \
  -v "$(pwd)/load-tests:/scripts" \
  -e BASE_URL="[http://host.docker.internal:5000](http://host.docker.internal:5000)" \
  grafana/k6 run /scripts/race-condition-idempotency.js
```
**Windows (PowerShell):**
```powershell
docker run --rm -i `
  -v "${PWD}/load-tests:/scripts" `
  -e BASE_URL="[http://host.docker.internal:5000](http://host.docker.internal:5000)" `
  grafana/k6 run /scripts/race-condition-idempotency.js
```
**Windows (CMD):**
```cmd
docker run --rm -i -v "%cd%/load-tests:/scripts" -e BASE_URL="[http://host.docker.internal:5000](http://host.docker.internal:5000)" grafana/k6 run /scripts/race-condition-idempotency.js
```
> **Tip:** If your API is running inside a Docker network and `host.docker.internal` isn't reachable, attach the container directly to the Compose network and point to the internal service address:
> ```bash
> docker run --rm -i --network paymentengine_default -v "$(pwd)/load-tests:/scripts" -e BASE_URL="http://payment-api:8080" grafana/k6 run /scripts/race-condition-idempotency.js
> ```

---

## 📸 Observability in Action

1. Send a request to `POST /api/payments` with a valid GUID `Idempotency-Key` header.
2. Open **Jaeger** (`http://localhost:16686`) and filter by service to inspect the full trace across HTTP, EF Core / SQL Server, and RabbitMQ.
3. Retry the exact same request and verify the cached response (`X-Cache-Lookup: Hit`) and unchanged account balances.


