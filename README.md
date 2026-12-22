# Azure Container Apps + OpenTelemetry: SRE Observability Lab

[![Deploy to Azure](https://aka.ms/deploytoazurebutton)](https://portal.azure.com/#create/Microsoft.Template/uri/https%3A%2F%2Fraw.githubusercontent.com%2F<your-username>%2Fazure-container-apps-opentelemetry-sre-lab%2Fmain%2Finfra%2Fazuredeploy.json)
![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)
![IaC](https://img.shields.io/badge/IaC-Bicep-0078D4)
![OpenTelemetry](https://img.shields.io/badge/Observability-OpenTelemetry-f5a800)
![Identity](https://img.shields.io/badge/Auth-Managed%20Identity-success)

> **Executive Summary:** A ready-to-run lab that shows engineering teams how to find the cause of a microservice incident using correlated traces, metrics and logs on Azure Container Apps. One `azd up` provisions the platform, SLO alerts and repeatable failure drills.

*The Deploy to Azure button provisions infrastructure only and needs a public copy of the template. Use `azd up` to deploy the application too.*

---

## 1. Business Problem & Use Cases
- **The Challenge:** In a distributed system one slow or failing dependency looks like "the app is down". Without correlated telemetry and agreed SLOs, teams guess, escalate and learn their monitoring gaps during a real outage.
- **Ideal For:** Platform and SRE teams adopting OpenTelemetry, B2B SaaS and FinTech engineering teams rehearsing incidents, and teams moving from VMs or monoliths to containers.
- **Key Outcomes:**
  - **End-to-end tracing:** one order followed across HTTP calls and a queue.
  - **SLO-based alerting:** error-budget burn rate instead of raw CPU thresholds.
  - **Passwordless data access:** Microsoft Entra managed identities; no access keys in code or configuration.
  - **Repeatable environments:** Dev, UAT and Prod from the same parameterized Bicep.
  - **Safe practice:** five reversible incident drills with runbooks.

---

## 2. Solution Architecture

```mermaid
flowchart LR
    User([Client / k6 load]) -->|HTTPS| GW[gateway-api]
    subgraph ACA[Azure Container Apps environment]
        GW --> ORD[order-api]
        ORD --> INV[inventory-api]
        ORD --> PAY[payment-api]
        WRK[fulfillment-worker]
    end
    ORD --> DB[(Cosmos DB)]
    INV --> DB
    ORD -->|order-created| SB[[Service Bus queue]]
    SB --> WRK
    WRK --> DB
    ACA -.->|OpenTelemetry| AI[Application Insights / Log Analytics]
    AI -.-> AL[SLO alerts and workbook]
```

### Architecture Decision Highlights
- **Compute:** Container Apps instead of AKS: no cluster to operate, and scale-to-zero in non-production.
- **Telemetry:** in-process Azure Monitor OpenTelemetry. The managed ACA agent cannot send metrics to Application Insights (ADR-0001).
- **Async path:** Service Bus, so the lab covers trace context across a queue, backlogs and dead letters.
- **Security boundary:** only the gateway is exposed; data services require Entra ID. PaaS endpoints remain public to keep lab cost low (ADR-0002). Add private endpoints and Service Bus Premium before handling real data.

---

## 3. Estimated Monthly Azure Cost (FinOps)

Planning estimates in USD, based on approximate East US list prices (December 2026). Verify for your region and agreement in the Azure Pricing Calculator.

| Environment | Included Resources | Est. Monthly Cost | Cost Optimization Lever |
| :--- | :--- | :--- | :--- |
| **Dev / Sandbox** | Container Apps (Consumption, min 0), Cosmos serverless, Service Bus Basic, ACR Basic, Log Analytics | ~$10 – $30 | Stop load tests; `azd down` when finished |
| **Production-like baseline** | 2 replicas per service, same data tier, ~20 GB logs, alerts | ~$110 – $220 | Tune sampling, log levels and daily cap |

Load tests, verbose logging and extra environments raise cost. A log daily cap also stops telemetry once reached, so alerts can go blind.

---

## 4. Quickstart Deployment (`azd up`)

### Prerequisites
- Azure subscription with `Contributor` and `User Access Administrator` (or `Owner`)
- [Azure Developer CLI](https://learn.microsoft.com/azure/developer/azure-developer-cli/), Azure CLI, .NET 10 SDK, Docker, Git
- PowerShell 7 or bash

### One-Command Provisioning
```bash
git clone https://github.com/<your-username>/azure-container-apps-opentelemetry-sre-lab.git
cd azure-container-apps-opentelemetry-sre-lab
azd auth login
az login
azd env new srelab-dev
azd env set ALERT_EMAIL you@example.com
azd env set CHAOS_ENABLED true      # dev and uat only
azd up
```
Choose the subscription and region when prompted.

### 4.1 Run locally
```bash
docker compose up -d --build
./scripts/smoke-test.sh            # PowerShell: ./scripts/smoke-test.ps1
docker compose down
```
The Aspire dashboard address is defined in `docker-compose.yml`.

### 4.2 Verify the deployment
1. Run `./scripts/smoke-test.sh`. It creates an order and waits for fulfillment.
2. Wait a few minutes for telemetry ingestion.
3. In Application Insights, open **Application map**, then **Transaction search**, and open one order's end-to-end trace.
4. Open the **SRE Lab** workbook.

```kusto
AppRequests
| where TimeGenerated > ago(30m)
| summarize requests=sum(ItemCount), failed=sumif(ItemCount, Success == false),
            p95=percentile(DurationMs, 95) by AppRoleName
```

### 4.3 Service level objectives
| Indicator (28 days) | Target |
| :--- | :--- |
| `POST /orders` non-5xx availability | 99.9% |
| `POST /orders` under 800 ms | 95% |
| Orders fulfilled within 60 s | 99% |

### 4.4 Run an incident drill
```bash
./scripts/load.sh 30               # terminal 1: 30 minutes of traffic
./scripts/fault.sh latency start   # terminal 2
# investigate: alert -> workbook -> trace -> logs
./scripts/fault.sh latency stop
```

| Scenario | What you practise | Runbook |
| :--- | :--- | :--- |
| `latency` | Finding a slow dependency in a trace | `docs/runbooks/latency.md` |
| `errors` | Error-budget burn and exceptions | `docs/runbooks/errors.md` |
| `poison` | Dead-letter triage | `docs/runbooks/poison.md` |
| `backlog` | Queue depth and worker scaling | `docs/runbooks/backlog.md` |
| `badrevision` | Failed rollout and revision health | `docs/runbooks/badrevision.md` |

### 4.5 Azure DevOps CI/CD
1. Push the repo to Azure Repos.
2. Follow `docs/azure-devops-setup.md`: create workload identity federation service connections, variable groups `srelab-dev|uat|prod`, and environments with approvals.
3. Create a pipeline from `.azdo/pipelines/azure-dev.yml`.

Pull requests are validated only. `main` deploys to Dev, then UAT and Prod after approval.

### 4.6 Tear down
```bash
azd down --purge
```
This deletes the environment's resources and telemetry. Check the listed resource group before confirming.

### 4.7 Troubleshooting
| Symptom | Check |
| :--- | :--- |
| Role assignment error during `azd up` | You need permission to assign roles |
| 403 from Cosmos DB or Service Bus right after deploy | Role propagation can take several minutes; restart the revision |
| No telemetry | Connection string, Monitoring Metrics Publisher role, daily cap |
| Broken trace at the queue | Messaging tracing enabled and message carries `traceparent` |
| Alert does not fire | `CHAOS_ENABLED`, load running, minimum request count, evaluation window |

More in `docs/troubleshooting.md`.

---

## 5. Repository Structure
```text
├── infra/            # Modular Bicep templates and compiled ARM template
├── src/              # .NET 10 APIs, worker and shared telemetry defaults
├── tests/            # Unit, integration, architecture and k6 load tests
├── scripts/          # Smoke test, load, fault injection, verify
├── .azdo/            # Multi-stage Azure DevOps YAML pipelines
├── .github/          # Copilot instructions, agents, prompts and skills
├── docs/             # Spec, ADRs, SLOs, KQL and runbooks
└── azure.yaml        # azd service definition
```

---

## Need Help Implementing This in Production?
Built and maintained by **Narendra Rawat**, Senior .NET, Azure & Agentic AI Architect (15+ years experience).
- **Architecture Audits & Custom Implementations:** [LinkedIn Profile URL] | [Portfolio / Booking Link]
- **Video Walkthroughs:** [YouTube Channel Link]
