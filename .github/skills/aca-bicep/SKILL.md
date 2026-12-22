---
name: aca-bicep
description: "Write Bicep and azd config for this lab on Azure Container Apps. Use for anything under infra or azure.yaml."
---
## Modules
`monitoring`, `identity`, `registry`, `cosmos`, `servicebus`, `keyvault`, `aca-environment`, `container-app` (one reusable module), `alerts`, `workbook`.

## Parameters
`environmentName`, `location`, `alertEmail`, `allowedIpRanges` (array), `logDailyCapGb`, `minReplicas`, `chaosEnabled`. Map them from azd env variables in `main.parameters.json` with safe defaults. `prod` must reject `chaosEnabled=true`.

## Roles (per identity, only what it needs)
- AcrPull: every service.
- Cosmos DB data-plane contributor (a `sqlRoleAssignments` child resource, not Azure RBAC): order, inventory, worker.
- Service Bus Data Sender: order. Data Receiver: worker and its KEDA scaler.
- Monitoring Metrics Publisher on Application Insights: every service.
- Cosmos databases and containers are created in Bicep; data-plane roles cannot create them.

## Pitfalls to handle
- Re-provisioning must not replace a deployed image with the placeholder. Use azd's `SERVICE_<NAME>_RESOURCE_EXISTS` pattern and read the existing image.
- Role assignments must exist before the app starts pulling images: add `dependsOn`.
- The worker's queue scale rule uses managed identity, not a connection string. It may scale to zero only outside prod.
- Target port and probes must match the Dockerfile. Internal calls use the app name over HTTP inside the environment.
- `azure.yaml`: five services, `host: containerapp`, `language: dotnet`, Docker build context at repo root, remote build enabled.
- Outputs: ACR endpoint, gateway URL, workspace ID, resource group.
