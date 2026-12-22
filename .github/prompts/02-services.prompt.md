---
agent: sre-lab-builder
description: "Phase 02: services, local stack, tests"
---
Implement every service and endpoint in the spec, including Cosmos DB and Service Bus access behind small interfaces, idempotent order creation and message processing, and dead-lettering after max delivery count.

Create `docker-compose.yml` with the services, the Aspire dashboard, the Service Bus emulator and the Cosmos DB emulator. Check current official image names, tags and configuration before writing it; pin tags. If an emulator cannot run on this machine, document running locally against Azure dev resources instead.

Tests: unit tests (order rules, fault injection, idempotency), integration tests with `WebApplicationFactory` and in-memory fakes, architecture tests (services reference only ServiceDefaults, not each other). Add `scripts/smoke-test`.

Verify: `dotnet test`; `docker compose up -d --build`; smoke test against localhost.
