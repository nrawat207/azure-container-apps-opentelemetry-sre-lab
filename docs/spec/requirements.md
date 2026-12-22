# Product specification (single source of truth)

If any instruction, prompt or skill conflicts with this file, this file wins.

## Objective
A repo where `azd up` deploys a working microservices system on Azure Container Apps (ACA) that emits correlated traces, metrics and logs, defines SLOs with alerts, and lets an engineer run and diagnose incidents.

## Services (.NET 10 LTS, minimal APIs, C#)
| Service | Ingress | Responsibility | Dependencies |
|---|---|---|---|
| gateway-api | external | Public API, request validation, rate limiting | order-api |
| order-api | internal | Create/read orders, publish `order-created` | inventory-api, payment-api, Cosmos DB, Service Bus |
| inventory-api | internal | Reserve stock | Cosmos DB |
| payment-api | internal | Simulated payment (no real provider) | none |
| fulfillment-worker | none | Consume queue `order-created`, mark order fulfilled; KEDA queue scaling | Service Bus, Cosmos DB |

Shared library `src/SreLab.ServiceDefaults`: OpenTelemetry, health checks, resilience, fault injection.

API: `POST /orders`, `GET /orders/{id}`, `GET /health/live`, `GET /health/ready`.

## Azure resources
ACA environment (Consumption), Container Registry (Basic), Cosmos DB for NoSQL (serverless), Service Bus (Basic, queue `order-created`), workspace-based Application Insights, Log Analytics (30-day retention, daily cap parameter), Key Vault (RBAC), one user-assigned identity per service, an Azure Monitor workbook, alert rules, an action group (email parameter).

## Telemetry decision (record as ADR-0001)
Apps export directly with `Azure.Monitor.OpenTelemetry.AspNetCore` (the worker uses `Azure.Monitor.OpenTelemetry.Exporter`). Do NOT rely on the ACA managed OpenTelemetry agent for Application Insights: that destination does not accept metrics. Locally, export OTLP to the Aspire dashboard.

## SLOs (28-day window)
| SLI | Target |
|---|---|
| Availability: non-5xx share of `POST /orders` at gateway | 99.9% |
| Latency: share of `POST /orders` under 800 ms | 95% |
| Freshness: share of orders fulfilled within 60 s | 99% |

Alerts: multi-window burn rate (fast 14.4x over 1h and 5m; slow 6x over 6h and 30m) for availability and latency, a backlog alert, and a dead-letter alert.

## Incident scenarios (toggled by environment variables, never by public endpoints)
| Name | Service | Setting | Expected signal |
|---|---|---|---|
| latency | inventory-api | `Chaos__LatencyMs=1500` | latency burn alert, slow dependency span |
| errors | payment-api | `Chaos__FailureRate=0.3` | availability burn alert, exceptions |
| poison | order-api | `Chaos__PoisonRate=0.1` | dead-letter alert |
| backlog | fulfillment-worker | `Chaos__ProcessingDelayMs=5000` | queue depth, freshness SLI drops |
| badrevision | order-api | `Chaos__FailReadiness=true` | new revision never becomes ready; old one keeps serving |

Chaos settings are ignored unless `Chaos__Enabled=true`, which is allowed only in dev and uat.

## Required scripts (each as `.ps1` and `.sh`)
- `scripts/smoke-test`: create an order, poll until fulfilled, exit non-zero on failure.
- `scripts/load [minutes]`: run `tests/load/orders.js` with k6 (Docker) against the gateway URL from `azd env get-values`.
- `scripts/fault <scenario> <start|stop>`: apply or remove a scenario with `az containerapp update`.
- `scripts/verify`: the full local quality gate (see the repo-verification skill).

## Repository layout
```
azure.yaml
global.json  Directory.Build.props  Directory.Packages.props
src/{SreLab.ServiceDefaults,GatewayApi,OrderApi,InventoryApi,PaymentApi,FulfillmentWorker}/
tests/{UnitTests,IntegrationTests,ArchitectureTests,load}/
infra/{main.bicep,main.parameters.json,azuredeploy.json,modules/}
.azdo/pipelines/{azure-dev.yml,templates/}
scripts/  docs/{adr,runbooks,slo.md,kql/}
docker-compose.yml
```

## Non-goals
Front end, real payments, multi-region, AKS, Dapr.

## Security and networking
Managed identity for all Azure data access; local/key auth disabled on Cosmos DB, Service Bus, Application Insights and ACR admin user. Only the gateway is public; optional `allowedIpRanges` restricts it. The public demo API has no user authentication, so it must hold only synthetic data. Endpoints of PaaS services are public by default: private endpoints for Service Bus need the Premium tier, which is out of scope for lab cost. Record this as ADR-0002.

## Definition of done
1. `scripts/verify` passes from a clean clone.
2. `azd up` succeeds in an empty subscription resource group, and a second `azd up` succeeds without resetting app images.
3. `scripts/smoke-test` passes; one trace spans gateway, order, inventory, payment and worker.
4. All five scenarios produce their expected signal and each has a runbook.
5. README commands have been executed as written.
Items 2-5 need a real subscription. Never mark them done without command output as evidence.
